using CRMFlorafern.api.Auditing;
using CRMFlorafern.api.Messaging;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.domain.Entities;
using CRMFlorafern.domain.Enums;
using CRMFlorafern.domain.Messaging;
using CRMFlorafern.infrastructure.data;
using CRMFlorafern.infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace CRMFlorafern.api.Email;

/// <summary>
/// Sends an Email campaign after its request has returned, so a long recipient list does not keep the
/// app waiting. CampaignsController claims the campaign first (Draft -> Sending, which can only happen
/// once, so a campaign is never sent twice) and saves its recipients as Pending; this class then emails
/// them one by one, saves Sent / Failed per recipient as it goes (the screen polls for progress), and
/// finishes the campaign (Sending -> Sent) with an audit log entry.
/// </summary>
public class CampaignEmailDispatcher
{
    /// <summary>A send that takes longer than this stops; whoever was not reached is marked Failed.</summary>
    private static readonly TimeSpan MaxDuration = TimeSpan.FromMinutes(15);

    public const string Interrupted = "Not sent: the server was restarted while this campaign was being sent.";

    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<CampaignEmailDispatcher> _logger;

    public CampaignEmailDispatcher(IServiceScopeFactory scopes, ILogger<CampaignEmailDispatcher> logger)
    {
        _scopes = scopes;
        _logger = logger;
    }

    /// <summary>Starts sending in the background. The shop and user come from the request that asked for it.</summary>
    public void Start(int campaignId, int tenantId, SubscriptionTier tier, int? branchId, int? userId) =>
        _ = Task.Run(() => RunAsync(campaignId, tenantId, tier, branchId, userId));

    private async Task RunAsync(int campaignId, int tenantId, SubscriptionTier tier, int? branchId, int? userId)
    {
        // Its own scope: the request's DbContext is gone by now.
        using var scope = _scopes.CreateScope();

        scope.ServiceProvider.GetRequiredService<ITenantContext>().SetTenant(tenantId, tier, branchId);

        // The scope's shop is set above, so this is that shop's own database.
        var db = scope.ServiceProvider.GetRequiredService<TenantDbContext>();
        var master = scope.ServiceProvider.GetRequiredService<MasterDbContext>();
        var sender = scope.ServiceProvider.GetRequiredService<IEmailSender>();
        var audit = scope.ServiceProvider.GetRequiredService<AuditLogger>();

        MarketingCampaign? campaign = null;

        try
        {
            campaign = await db.MarketingCampaigns
                .Include(c => c.Recipients)
                .FirstOrDefaultAsync(c => c.CampaignId == campaignId);

            if (campaign == null || campaign.Status != CampaignStatus.Sending)
                return;

            var pending = campaign.Recipients.Where(r => r.DeliveryStatus == DeliveryStatus.Pending).ToList();
            var customerIds = pending.Select(r => r.CustomerId).ToList();

            var names = await db.Customers
                .AsNoTracking()
                .Where(c => customerIds.Contains(c.CustomerId))
                .Select(c => new { c.CustomerId, c.FirstName, c.LastName })
                .ToDictionaryAsync(c => c.CustomerId);

            string shopName = await ShopName.OfAsync(master, tenantId);

            var messages = pending.Select(r =>
            {
                names.TryGetValue(r.CustomerId, out var n);
                string firstName = n?.FirstName ?? "Customer";

                return new EmailMessage(
                    r.Email ?? string.Empty,
                    $"{firstName} {n?.LastName}".Trim(),
                    campaign.Name,
                    CampaignEmail.Body(campaign.Message, firstName, shopName),
                    shopName);
            }).ToList();

            using var limit = new CancellationTokenSource(MaxDuration);
            int index = 0;

            // Results arrive in the order of the messages; each one is saved straight away.
            await sender.SendAsync(messages, async result =>
            {
                var recipient = pending[index++];

                recipient.DeliveryStatus = result.Sent ? DeliveryStatus.Sent : DeliveryStatus.Failed;
                recipient.Error = result.Sent ? null : Truncate(result.Error!, 300);
                recipient.SentAt = result.Sent ? DateTime.UtcNow : null;

                if (result.Sent) campaign.SentCount++;
                else campaign.FailedCount++;

                await db.SaveChangesAsync();
            }, limit.Token);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Sending campaign {CampaignId} stopped unexpectedly", campaignId);
        }

        if (campaign == null || campaign.Status != CampaignStatus.Sending)
            return;

        try
        {
            // Anyone still Pending was not reached (an unexpected error above).
            foreach (var r in campaign.Recipients.Where(r => r.DeliveryStatus == DeliveryStatus.Pending))
            {
                r.DeliveryStatus = DeliveryStatus.Failed;
                r.Error = "Not sent: sending stopped unexpectedly.";
            }

            campaign.SentCount = campaign.Recipients.Count(r => r.DeliveryStatus == DeliveryStatus.Sent);
            campaign.FailedCount = campaign.Recipients.Count(r => r.DeliveryStatus == DeliveryStatus.Failed);
            campaign.Status = CampaignStatus.Sent;
            campaign.SentAt = DateTime.UtcNow;

            await db.SaveChangesAsync();

            string redirected = sender.RedirectAllTo.Length > 0 ? $" All redirected to {sender.RedirectAllTo} (demo mode)." : string.Empty;

            await audit.LogAsync(AuditActions.CampaignSent,
                $"Emailed campaign '{campaign.Name}': sent to {campaign.SentCount:N0} of {campaign.RecipientCount:N0} " +
                $"customer{(campaign.RecipientCount == 1 ? "" : "s")}, {campaign.FailedCount:N0} failed.{redirected}",
                "Campaign", campaign.CampaignId, actingUserId: userId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Could not finish campaign {CampaignId} after sending", campaignId);
        }
    }

    /// <summary>
    /// At start-up, for each shop's database: a campaign still "Sending" was cut off by a restart. It is closed as Sent, with the
    /// recipients who were not reached marked Failed, so it is never left in between (or sent again).
    /// </summary>
    public static async Task RecoverInterruptedAsync(TenantDbContext db)
    {
        var stuck = await db.MarketingCampaigns
            .IgnoreQueryFilters()
            .Include(c => c.Recipients)
            .Where(c => c.Status == CampaignStatus.Sending)
            .ToListAsync();

        foreach (var campaign in stuck)
        {
            foreach (var r in campaign.Recipients.Where(r => r.DeliveryStatus == DeliveryStatus.Pending))
            {
                r.DeliveryStatus = DeliveryStatus.Failed;
                r.Error = Interrupted;
            }

            campaign.SentCount = campaign.Recipients.Count(r => r.DeliveryStatus == DeliveryStatus.Sent);
            campaign.FailedCount = campaign.Recipients.Count(r => r.DeliveryStatus == DeliveryStatus.Failed);
            campaign.Status = CampaignStatus.Sent;
            campaign.SentAt ??= DateTime.UtcNow;
        }

        if (stuck.Count > 0)
            await db.SaveChangesAsync();
    }

    private static string Truncate(string text, int max) =>
        text.Length <= max ? text : text[..(max - 1)] + "…";
}

/// <summary>The text of a campaign email: the personalised message, then who it is from and why they got it.</summary>
public static class CampaignEmail
{
    public static string Body(string template, string firstName, string shopName) =>
        MessageTemplate.Fill(template, firstName, shopName) +
        $"\n\n--\n{shopName}\n" +
        $"You are receiving this email because you agreed to receive updates from {shopName}. " +
        "To stop receiving them, reply to this email and let us know.";
}
