using CRMFlorafern.api.Analytics;
using CRMFlorafern.api.Auditing;
using CRMFlorafern.api.Email;
using CRMFlorafern.api.Marketing;
using CRMFlorafern.api.Messaging;
using CRMFlorafern.api.Security;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.domain.Entities;
using CRMFlorafern.domain.Enums;
using CRMFlorafern.domain.Messaging;
using CRMFlorafern.infrastructure.data;
using CRMFlorafern.infrastructure.Tenancy;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRMFlorafern.api.Controllers;

/// <summary>
/// Marketing Campaigns: draft a message for an audience of consenting customers. Email campaigns are
/// sent by the app (send-email, with a result per recipient); SMS and Facebook campaigns are sent by
/// staff themselves and then recorded with "Mark as Sent".
/// </summary>
[ApiController]
[Route("api/campaigns")]
[SessionAuth(UserRole.Owner, UserRole.Manager)]
[RequireFeature(Feature.Actions)]   // Small and Enterprise plans
public class CampaignsController : ControllerBase
{
    private static readonly string[] Channels = { "SMS", "Email", "Facebook" };

    private static readonly (string Key, string Label, string Description)[] Audiences =
    {
        (CampaignAudience.All, "All customers", "Every active customer who agreed to receive marketing."),
        (CampaignAudience.Birthdays, "Birthdays this month", "Customers with a birthday saved for this month."),
        (CustomerSegments.Champions, "Champions", CustomerSegments.DescriptionOf(CustomerSegments.Champions) + "."),
        (CustomerSegments.Loyal, "Loyal", CustomerSegments.DescriptionOf(CustomerSegments.Loyal) + "."),
        (CustomerSegments.Promising, "New & Promising", CustomerSegments.DescriptionOf(CustomerSegments.Promising) + "."),
        (CustomerSegments.AtRisk, "At Risk", CustomerSegments.DescriptionOf(CustomerSegments.AtRisk) + "."),
        (CustomerSegments.NeedsAttention, "Needs Attention", CustomerSegments.DescriptionOf(CustomerSegments.NeedsAttention) + "."),
        (CustomerSegments.Lost, "Lost", CustomerSegments.DescriptionOf(CustomerSegments.Lost) + ".")
    };

    private readonly TenantDbContext _db;
    private readonly MasterDbContext _master;   // accounts and the shop's name (master database)
    private readonly AuditLogger _audit;
    private readonly ITenantContext _tenant;
    private readonly IEmailSender _email;
    private readonly CampaignEmailDispatcher _dispatcher;

    public CampaignsController(TenantDbContext db, MasterDbContext master, AuditLogger audit, ITenantContext tenant, IEmailSender email,
        CampaignEmailDispatcher dispatcher)
    {
        _db = db;
        _master = master;
        _audit = audit;
        _tenant = tenant;
        _email = email;
        _dispatcher = dispatcher;
    }

    // =============================================================
    // GET: api/campaigns
    // =============================================================

    [HttpGet]
    public async Task<ActionResult<List<CampaignDto>>> GetCampaigns()
    {
        var campaigns = await _db.MarketingCampaigns
            .AsNoTracking()
            .OrderByDescending(c => c.CreatedAt)
            .ToListAsync();

        var names = await UserNamesAsync(campaigns.SelectMany(c => new[] { c.CreatedByUserId, c.SentByUserId }));

        // Drafts show how many customers they would reach right now.
        var audience = await CampaignAudience.LoadAsync(_db);

        return Ok(campaigns.Select(c =>
        {
            int count = c.Status != CampaignStatus.Draft
                ? c.RecipientCount
                : audience.Filter(c.Audience, c.Channel).Count;

            return ToDto(c, count, names);
        }).ToList());
    }

    // =============================================================
    // GET: api/campaigns/5   (the screen polls this while a campaign is Sending)
    // =============================================================

    [HttpGet("{id:int}")]
    public async Task<ActionResult<CampaignDto>> GetCampaign(int id)
    {
        var campaign = await _db.MarketingCampaigns.AsNoTracking().FirstOrDefaultAsync(c => c.CampaignId == id);
        if (campaign == null)
            return NotFound(new { message = "Campaign not found." });

        return Ok(await ToDtoAsync(campaign));
    }

    // =============================================================
    // GET: api/campaigns/email-settings
    // =============================================================

    /// <summary>Whether Send Email can work, and the demo redirect address if one is set.</summary>
    [HttpGet("email-settings")]
    public ActionResult<CampaignEmailSettingsDto> GetEmailSettings() =>
        Ok(new CampaignEmailSettingsDto { Configured = _email.IsConfigured, RedirectAllTo = _email.RedirectAllTo });

    // =============================================================
    // GET: api/campaigns/audiences
    // =============================================================

    [HttpGet("audiences")]
    public async Task<ActionResult<List<CampaignAudienceDto>>> GetAudiences()
    {
        var audience = await CampaignAudience.LoadAsync(_db);

        return Ok(Audiences.Select(a => new CampaignAudienceDto
        {
            Key = a.Key,
            Label = a.Label,
            Description = a.Description,
            SmsCount = audience.Filter(a.Key, "SMS").Count,
            EmailCount = audience.Filter(a.Key, "Email").Count,
            FacebookCount = audience.Filter(a.Key, "Facebook").Count
        }).ToList());
    }

    // =============================================================
    // GET: api/campaigns/5/recipients
    // =============================================================

    /// <summary>Draft: who it would go to now. Sent: who it went to (frozen when marked as sent).</summary>
    [HttpGet("{id:int}/recipients")]
    public async Task<ActionResult<List<CampaignRecipientDto>>> GetRecipients(int id)
    {
        var campaign = await _db.MarketingCampaigns.AsNoTracking().FirstOrDefaultAsync(c => c.CampaignId == id);
        if (campaign == null)
            return NotFound(new { message = "Campaign not found." });

        string shopName = await ShopName.OfAsync(_master, campaign.TenantId);

        if (campaign.Status == CampaignStatus.Draft)
        {
            var members = (await CampaignAudience.LoadAsync(_db)).Filter(campaign.Audience, campaign.Channel);

            return Ok(members
                .OrderBy(m => m.FirstName)
                .ThenBy(m => m.LastName)
                .Select(m => new CampaignRecipientDto
                {
                    CustomerId = m.CustomerId,
                    CustomerName = $"{m.FirstName} {m.LastName}".Trim(),
                    ContactNumber = m.ContactNumber,
                    Email = m.Email,
                    PersonalizedMessage = MessageTemplate.Fill(campaign.Message, m.FirstName, shopName)
                })
                .ToList());
        }

        // Sending or Sent: the saved list, with what happened to each email.
        var saved = await _db.CampaignRecipients
            .AsNoTracking()
            .Where(r => r.CampaignId == id)
            .Select(r => new
            {
                r.CustomerId,
                r.Customer!.FirstName,
                r.Customer.LastName,
                r.Customer.ContactNumber,
                CurrentEmail = r.Customer.Email,
                r.Email,
                r.DeliveryStatus,
                r.Error
            })
            .ToListAsync();

        return Ok(saved
            .OrderBy(r => r.FirstName)
            .ThenBy(r => r.LastName)
            .Select(r => new CampaignRecipientDto
            {
                CustomerId = r.CustomerId,
                CustomerName = $"{r.FirstName} {r.LastName}".Trim(),
                ContactNumber = r.ContactNumber,
                Email = r.Email ?? r.CurrentEmail,   // the address it was sent to, when the app emailed it
                PersonalizedMessage = MessageTemplate.Fill(campaign.Message, r.FirstName, shopName),
                DeliveryStatus = r.DeliveryStatus ?? string.Empty,
                Error = r.Error ?? string.Empty
            })
            .ToList());
    }

    // =============================================================
    // POST / PUT / DELETE (drafts only)
    // =============================================================

    [HttpPost]
    public async Task<ActionResult<CampaignDto>> CreateCampaign([FromBody] SaveCampaignRequest request)
    {
        if (Validate(request) is string error)
            return BadRequest(new { message = error });

        var campaign = new MarketingCampaign
        {
            Name = request.Name.Trim(),
            Message = request.Message.Trim(),
            Channel = NormalizeChannel(request.Channel)!,
            Audience = request.Audience,
            Status = "Draft",
            CreatedByUserId = CurrentUserId()
        };

        _db.MarketingCampaigns.Add(campaign);
        await _db.SaveChangesAsync();

        return CreatedAtAction(nameof(GetCampaigns), null, await ToDtoAsync(campaign));
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<CampaignDto>> UpdateCampaign(int id, [FromBody] SaveCampaignRequest request)
    {
        var campaign = await _db.MarketingCampaigns.FirstOrDefaultAsync(c => c.CampaignId == id);
        if (campaign == null)
            return NotFound(new { message = "Campaign not found." });

        if (campaign.Status != "Draft")
            return BadRequest(new { message = "A campaign that is being sent or was already sent cannot be changed." });

        if (Validate(request) is string error)
            return BadRequest(new { message = error });

        campaign.Name = request.Name.Trim();
        campaign.Message = request.Message.Trim();
        campaign.Channel = NormalizeChannel(request.Channel)!;
        campaign.Audience = request.Audience;

        await _db.SaveChangesAsync();
        return Ok(await ToDtoAsync(campaign));
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteCampaign(int id)
    {
        var campaign = await _db.MarketingCampaigns.FirstOrDefaultAsync(c => c.CampaignId == id);
        if (campaign == null)
            return NotFound(new { message = "Campaign not found." });

        if (campaign.Status != "Draft")
            return BadRequest(new { message = "A campaign that was already sent is kept as a record and cannot be deleted." });

        _db.MarketingCampaigns.Remove(campaign);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    // =============================================================
    // POST: api/campaigns/5/send-email   (Email campaigns: the app sends it)
    // =============================================================

    /// <summary>
    /// Starts emailing the campaign to its audience (consenting customers with an email address) and
    /// returns at once with Status = Sending; the emails go out in the background
    /// (CampaignEmailDispatcher) and GET api/campaigns/{id} shows the progress. The recipient list is
    /// frozen here, as with Mark as Sent.
    /// </summary>
    [HttpPost("{id:int}/send-email")]
    public async Task<ActionResult<CampaignDto>> SendEmail(int id)
    {
        var campaign = await _db.MarketingCampaigns.FirstOrDefaultAsync(c => c.CampaignId == id);
        if (campaign == null)
            return NotFound(new { message = "Campaign not found." });

        if (campaign.Channel != "Email")
            return BadRequest(new { message = $"Only Email campaigns can be sent from here. Send this {campaign.Channel} campaign yourself, then use Mark as Sent." });

        if (campaign.Status == CampaignStatus.Sending)
            return Conflict(new { message = "This campaign is being sent right now." });

        if (campaign.Status != CampaignStatus.Draft)
            return BadRequest(new { message = "This campaign was already sent." });

        if (!_email.IsConfigured)
            return BadRequest(new { message = EmailSenderMessages.NotConfigured });

        var recipients = (await CampaignAudience.LoadAsync(_db)).Filter(campaign.Audience, campaign.Channel);

        if (recipients.Count == 0)
            return BadRequest(new { message = "No consenting customers with an email address are in this audience." });

        // Claim it: only one request can move it from Draft to Sending, so a double click or a retry
        // can never send the same campaign twice.
        int claimed = await _db.MarketingCampaigns
            .Where(c => c.CampaignId == id && c.Status == CampaignStatus.Draft)
            .ExecuteUpdateAsync(set => set.SetProperty(c => c.Status, CampaignStatus.Sending));

        if (claimed == 0)
            return Conflict(new { message = "This campaign is already being sent." });

        try
        {
            // Freeze who it goes to (and to which address), so later changes do not rewrite history.
            foreach (var m in recipients)
            {
                campaign.Recipients.Add(new CampaignRecipient
                {
                    CustomerId = m.CustomerId,
                    Email = m.Email.Trim(),
                    DeliveryStatus = DeliveryStatus.Pending
                });
            }

            campaign.Status = CampaignStatus.Sending;
            campaign.SentByUserId = CurrentUserId();
            campaign.RecipientCount = recipients.Count;

            await _db.SaveChangesAsync();
        }
        catch
        {
            // Nothing was sent: give the campaign back as a draft.
            await _db.MarketingCampaigns
                .Where(c => c.CampaignId == id && c.Status == CampaignStatus.Sending)
                .ExecuteUpdateAsync(set => set.SetProperty(c => c.Status, CampaignStatus.Draft));
            throw;
        }

        _dispatcher.Start(id, campaign.TenantId, _tenant.Tier ?? SubscriptionTier.Small, _tenant.BranchId, CurrentUserId());

        return Accepted(await ToDtoAsync(campaign));
    }

    // =============================================================
    // POST: api/campaigns/5/send   (SMS / Facebook: record that it was sent)
    // =============================================================

    [HttpPost("{id:int}/send")]
    public async Task<ActionResult<CampaignDto>> MarkAsSent(int id)
    {
        var campaign = await _db.MarketingCampaigns.FirstOrDefaultAsync(c => c.CampaignId == id);
        if (campaign == null)
            return NotFound(new { message = "Campaign not found." });

        if (campaign.Status != CampaignStatus.Draft)
            return BadRequest(new { message = "This campaign was already marked as sent." });

        if (campaign.Channel == "Email")
            return BadRequest(new { message = "Email campaigns are sent by the app: use Send Email." });

        var recipients = (await CampaignAudience.LoadAsync(_db)).Filter(campaign.Audience, campaign.Channel);

        if (recipients.Count == 0)
            return BadRequest(new { message = "No consenting customers are in this audience for this channel." });

        // Freeze who it went to, so later changes in segments or consent do not rewrite history.
        foreach (var m in recipients)
            campaign.Recipients.Add(new CampaignRecipient { CustomerId = m.CustomerId });

        campaign.Status = "Sent";
        campaign.SentAt = DateTime.UtcNow;
        campaign.SentByUserId = CurrentUserId();
        campaign.RecipientCount = recipients.Count;

        await _db.SaveChangesAsync();

        await _audit.LogAsync(AuditActions.CampaignSent,
            $"Marked campaign '{campaign.Name}' as sent by {campaign.Channel} to {recipients.Count:N0} " +
            $"customer{(recipients.Count == 1 ? "" : "s")}.", "Campaign", campaign.CampaignId);

        return Ok(await ToDtoAsync(campaign));
    }

    // =============================================================
    // other helpers
    // =============================================================

    private static string? NormalizeChannel(string? channel) =>
        Channels.FirstOrDefault(c => c.Equals((channel ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase));

    private static string? Validate(SaveCampaignRequest? r)
    {
        if (r == null || string.IsNullOrWhiteSpace(r.Name))
            return "Campaign name is required.";

        if (r.Name.Trim().Length > 150)
            return "Campaign name must be 150 characters or fewer.";

        if (string.IsNullOrWhiteSpace(r.Message))
            return "Please write the message.";

        if (r.Message.Trim().Length > 1000)
            return "The message must be 1000 characters or fewer.";

        if (NormalizeChannel(r.Channel) == null)
            return "Choose a channel: SMS, Email or Facebook.";

        if (!Audiences.Any(a => a.Key == r.Audience))
            return "Choose an audience.";

        return null;
    }

    private static string AudienceLabel(string key) =>
        Audiences.FirstOrDefault(a => a.Key == key).Label ?? key;

    private async Task<Dictionary<int, string>> UserNamesAsync(IEnumerable<int?> ids)
    {
        var wanted = ids.Where(i => i.HasValue).Select(i => i!.Value).Distinct().ToList();

        return await _master.Users
            .AsNoTracking()
            .Where(u => wanted.Contains(u.UserId))
            .ToDictionaryAsync(u => u.UserId, u => (u.FirstName + " " + u.LastName).Trim());
    }

    private async Task<CampaignDto> ToDtoAsync(MarketingCampaign c)
    {
        int count = c.Status != CampaignStatus.Draft
            ? c.RecipientCount
            : (await CampaignAudience.LoadAsync(_db)).Filter(c.Audience, c.Channel).Count;

        return ToDto(c, count, await UserNamesAsync(new[] { c.CreatedByUserId, c.SentByUserId }));
    }

    private static CampaignDto ToDto(MarketingCampaign c, int recipientCount, Dictionary<int, string> names) => new()
    {
        CampaignId = c.CampaignId,
        Name = c.Name,
        Message = c.Message,
        Channel = c.Channel,
        Audience = c.Audience,
        AudienceLabel = AudienceLabel(c.Audience),
        Status = c.Status,
        RecipientCount = recipientCount,
        CreatedAt = c.CreatedAt,
        CreatedBy = c.CreatedByUserId is int cb && names.TryGetValue(cb, out var cn) ? cn : string.Empty,
        SentAt = c.SentAt,
        SentBy = c.SentByUserId is int sb && names.TryGetValue(sb, out var sn) ? sn : string.Empty,

        // Emailed by the app: it is Sending, or it has per-recipient results. (An Email campaign recorded
        // with Mark as Sent before Send Email existed has neither.)
        Emailed = c.Channel == "Email" && (c.Status == CampaignStatus.Sending || c.SentCount + c.FailedCount > 0),
        SentCount = c.SentCount,
        FailedCount = c.FailedCount
    };

    private int? CurrentUserId() =>
        HttpContext.Items.TryGetValue(SessionAuthAttribute.UserIdKey, out var uid) && uid is int id ? id : null;
}
