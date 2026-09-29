using CRMFlorafern.api.Analytics;
using CRMFlorafern.api.Auditing;
using CRMFlorafern.api.Messaging;
using CRMFlorafern.api.Security;
using CRMFlorafern.api.Time;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.domain.Entities;
using CRMFlorafern.domain.Enums;
using CRMFlorafern.domain.Messaging;
using CRMFlorafern.infrastructure.data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRMFlorafern.api.Controllers;

/// <summary>
/// Marketing Campaigns: draft a message for an audience of consenting customers, then record it as
/// sent. Nothing is actually sent from here - the same pattern as occasion reminders.
/// </summary>
[ApiController]
[Route("api/campaigns")]
[SessionAuth(UserRole.Owner, UserRole.Manager)]
[RequireFeature(Feature.Actions)]   // Small and Enterprise plans
public class CampaignsController : ControllerBase
{
    private static readonly string[] Channels = { "SMS", "Email", "Facebook" };

    private const string AllAudience = "All";
    private const string BirthdayAudience = "Birthdays";

    private static readonly (string Key, string Label, string Description)[] Audiences =
    {
        (AllAudience, "All customers", "Every active customer who agreed to receive marketing."),
        (BirthdayAudience, "Birthdays this month", "Customers with a birthday saved for this month."),
        (CustomerSegments.Champions, "Champions", CustomerSegments.DescriptionOf(CustomerSegments.Champions) + "."),
        (CustomerSegments.Loyal, "Loyal", CustomerSegments.DescriptionOf(CustomerSegments.Loyal) + "."),
        (CustomerSegments.Promising, "New & Promising", CustomerSegments.DescriptionOf(CustomerSegments.Promising) + "."),
        (CustomerSegments.AtRisk, "At Risk", CustomerSegments.DescriptionOf(CustomerSegments.AtRisk) + "."),
        (CustomerSegments.NeedsAttention, "Needs Attention", CustomerSegments.DescriptionOf(CustomerSegments.NeedsAttention) + "."),
        (CustomerSegments.Lost, "Lost", CustomerSegments.DescriptionOf(CustomerSegments.Lost) + ".")
    };

    private readonly CrmDbContext _db;
    private readonly AuditLogger _audit;

    public CampaignsController(CrmDbContext db, AuditLogger audit)
    {
        _db = db;
        _audit = audit;
    }

    private sealed record Member(int CustomerId, string FirstName, string LastName, string ContactNumber, string Email);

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
        var members = await ConsentingCustomersAsync();
        var segments = await CustomerSegments.ForShopAsync(_db);
        var birthdays = await BirthdayCustomerIdsAsync();

        return Ok(campaigns.Select(c =>
        {
            int count = c.Status == "Sent"
                ? c.RecipientCount
                : Filter(members, c.Audience, c.Channel, segments, birthdays).Count;

            return ToDto(c, count, names);
        }).ToList());
    }

    // =============================================================
    // GET: api/campaigns/audiences
    // =============================================================

    [HttpGet("audiences")]
    public async Task<ActionResult<List<CampaignAudienceDto>>> GetAudiences()
    {
        var members = await ConsentingCustomersAsync();
        var segments = await CustomerSegments.ForShopAsync(_db);
        var birthdays = await BirthdayCustomerIdsAsync();

        return Ok(Audiences.Select(a => new CampaignAudienceDto
        {
            Key = a.Key,
            Label = a.Label,
            Description = a.Description,
            SmsCount = Filter(members, a.Key, "SMS", segments, birthdays).Count,
            EmailCount = Filter(members, a.Key, "Email", segments, birthdays).Count,
            FacebookCount = Filter(members, a.Key, "Facebook", segments, birthdays).Count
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

        List<Member> members;

        if (campaign.Status == "Sent")
        {
            members = await _db.CampaignRecipients
                .AsNoTracking()
                .Where(r => r.CampaignId == id)
                .Select(r => new Member(r.CustomerId, r.Customer!.FirstName, r.Customer.LastName,
                    r.Customer.ContactNumber, r.Customer.Email))
                .ToListAsync();
        }
        else
        {
            members = Filter(await ConsentingCustomersAsync(), campaign.Audience, campaign.Channel,
                await CustomerSegments.ForShopAsync(_db), await BirthdayCustomerIdsAsync());
        }

        string shopName = await ShopName.OfAsync(_db, campaign.TenantId);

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
            return BadRequest(new { message = "A campaign that was already sent cannot be changed." });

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
    // POST: api/campaigns/5/send   (record that it was sent)
    // =============================================================

    [HttpPost("{id:int}/send")]
    public async Task<ActionResult<CampaignDto>> MarkAsSent(int id)
    {
        var campaign = await _db.MarketingCampaigns.FirstOrDefaultAsync(c => c.CampaignId == id);
        if (campaign == null)
            return NotFound(new { message = "Campaign not found." });

        if (campaign.Status == "Sent")
            return BadRequest(new { message = "This campaign was already marked as sent." });

        var recipients = Filter(await ConsentingCustomersAsync(), campaign.Audience, campaign.Channel,
            await CustomerSegments.ForShopAsync(_db), await BirthdayCustomerIdsAsync());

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
    // audience helpers
    // =============================================================

    /// <summary>Active customers who agreed to marketing. Nobody else is ever included.</summary>
    private Task<List<Member>> ConsentingCustomersAsync() =>
        _db.Customers
            .AsNoTracking()
            .Where(c => c.IsActive && c.Preference != null && c.Preference.MarketingConsent)
            .Select(c => new Member(c.CustomerId, c.FirstName, c.LastName, c.ContactNumber, c.Email))
            .ToListAsync();

    private async Task<HashSet<int>> BirthdayCustomerIdsAsync()
    {
        int month = ShopClock.Now.Month;   // local (Manila) month

        return (await _db.CustomerOccasions
                .AsNoTracking()
                .Where(o => o.OccasionType == "Birthday" && o.OccasionDate.Month == month)
                .Select(o => o.CustomerId)
                .ToListAsync())
            .ToHashSet();
    }

    private static List<Member> Filter(
        List<Member> members, string audience, string channel,
        Dictionary<int, string> segments, HashSet<int> birthdays)
    {
        IEnumerable<Member> query = audience switch
        {
            AllAudience => members,
            BirthdayAudience => members.Where(m => birthdays.Contains(m.CustomerId)),
            _ => members.Where(m => segments.TryGetValue(m.CustomerId, out var s) && s == audience)
        };

        // Only customers the channel can actually reach.
        query = channel switch
        {
            "SMS" => query.Where(m => !string.IsNullOrWhiteSpace(m.ContactNumber)),
            "Email" => query.Where(m => m.Email.Contains('@')),
            _ => query
        };

        return query.ToList();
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

        return await _db.Users
            .AsNoTracking()
            .Where(u => wanted.Contains(u.UserId))
            .ToDictionaryAsync(u => u.UserId, u => (u.FirstName + " " + u.LastName).Trim());
    }

    private async Task<CampaignDto> ToDtoAsync(MarketingCampaign c)
    {
        int count = c.Status == "Sent"
            ? c.RecipientCount
            : Filter(await ConsentingCustomersAsync(), c.Audience, c.Channel,
                await CustomerSegments.ForShopAsync(_db), await BirthdayCustomerIdsAsync()).Count;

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
        SentBy = c.SentByUserId is int sb && names.TryGetValue(sb, out var sn) ? sn : string.Empty
    };

    private int? CurrentUserId() =>
        HttpContext.Items.TryGetValue(SessionAuthAttribute.UserIdKey, out var uid) && uid is int id ? id : null;
}
