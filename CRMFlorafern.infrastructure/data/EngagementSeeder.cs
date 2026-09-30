using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CRMFlorafern.domain.Entities;
using CRMFlorafern.domain.Enums;
using CRMFlorafern.domain.Feedback;
using CRMFlorafern.domain.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace CRMFlorafern.infrastructure.data;

/// <summary>
/// Demo Feedback &amp; Inquiries (every plan) and Marketing Campaigns (plans with the Actions feature) for the
/// shop whose database is given, so those screens are not empty in a demo. Runs after DemoDataSeeder (it
/// needs the shop's customers and staff). Each part only runs while the shop has none of those rows yet, and a
/// fixed random seed per plan gives the same data after every reset.
/// </summary>
public static class EngagementSeeder
{
    /// <summary>
    /// The customer ids a campaign with this audience and channel would go to right now (the API's
    /// CampaignAudience rules: consenting, in the audience, reachable on the channel).
    /// </summary>
    public delegate Task<IReadOnlyList<int>> CampaignRecipients(string audience, string channel);

    private sealed record FeedbackSeed(string Type, string Subject, string Message, string Resolution);

    private static readonly FeedbackSeed[] FeedbackSeeds =
    {
        new("Inquiry", "Bouquet price for a debut",
            "Hi! How much is a bouquet of 18 red roses for my daughter's debut on the 20th? Can you add baby's breath too?",
            "Quoted ₱2,350 for 18 red roses with baby's breath, delivered to the venue. The customer will confirm by Friday."),
        new("Inquiry", "Same-day delivery",
            "Can you still deliver a bouquet today to an office in Bajada if I order before 2 PM?",
            "Same-day delivery is available for orders placed before 2 PM. Order taken and delivered at 4:30 PM."),
        new("Complaint", "Roses wilted after one day",
            "The dozen roses I bought yesterday are already drooping. I expected them to last at least a week.",
            "Apologized and replaced the bouquet free of charge. Shared care tips: trim the stems and change the water daily."),
        new("Complaint", "Late delivery for our anniversary",
            "The anniversary bouquet arrived almost two hours after the time we agreed, so the surprise was ruined.",
            "Apologized, refunded the delivery fee and gave a ₱200 voucher. Evening deliveries now get an extra rider."),
        new("Feedback", "Thank you for the wedding flowers",
            "Thank you for the beautiful centerpieces and bridal bouquet at our wedding last Saturday. Our guests loved them!",
            "Thanked the couple and asked if we may post photos of the arrangements on our Facebook page."),
        new("Inquiry", "Custom arrangement in company colors",
            "I'd like a custom arrangement in our company colors (blue and gold) for our anniversary event. Is that possible?",
            "Sent three design options with prices. The customer chose option 2 for the event on the 15th."),
        new("Inquiry", "Sympathy wreath for tomorrow",
            "Do you have a sympathy wreath available for delivery to a chapel in Matina tomorrow morning?",
            "Confirmed a carnation wreath is available and scheduled the delivery for 7 AM."),
        new("Feedback", "Very helpful florist",
            "Your florist helped me choose flowers for my mom's birthday and even wrote the card for me. Great service!",
            "Shared the feedback with the whole team at the morning huddle."),
        new("Complaint", "Name misspelled on the card",
            "The card that came with my bouquet had the recipient's name misspelled.",
            "Apologized, reprinted the card and delivered it with a complimentary single-stem rose."),
        new("Inquiry", "Bulk order for a graduation",
            "How much would 30 small sunflower bouquets cost for a graduation? Do you give a discount for bulk orders?",
            "Quoted ₱350 each with a 10% bulk discount. Waiting for the final count from the school."),
        new("Feedback", "Orchid still blooming",
            "The potted orchid I bought last month is still blooming beautifully. Thank you!",
            "Thanked the customer and sent orchid care tips for after the blooms fall."),
        new("Inquiry", "Paying by GCash for a pre-order",
            "Can I pay through GCash for a pre-order and pick it up on Saturday?",
            "GCash is accepted. Sent the shop's GCash details and confirmed the pre-order for Saturday pickup."),
        new("Complaint", "Counter price higher than the Facebook post",
            "The price at the counter was higher than the one in your Facebook post for the tulip arrangement.",
            "The post still showed last month's promo price. Honored the posted price and updated the post."),
        new("Inquiry", "Weekly flowers for a restaurant",
            "Do you offer weekly flowers for a restaurant? We need fresh table flowers every Monday.",
            "Offered a weekly table-arrangement package. The owner will visit the shop to finalize it.")
    };

    private static readonly (string Name, string Number)[] WalkIns =
    {
        ("Rowena Dizon", "0917 845 2210"),
        ("Mark Anthony Ilagan", "0998 331 7645"),
        ("Jenny Uy", "0926 554 1093")
    };

    public static async Task SeedAsync(TenantDbContext db, MasterDbContext master, int tenantId, SubscriptionTier tier, CampaignRecipients campaignRecipients)
    {
        try
        {
            // The shop's staff accounts are in the master database.
            var staff = await master.Users
                .AsNoTracking()
                .Where(u => u.TenantId == tenantId && u.IsActive)
                .Select(u => new { u.UserId, u.Role })
                .ToListAsync();

            if (staff.Count == 0)
                return;

            var anyone = staff.Select(s => s.UserId).ToList();
            var managers = staff.Where(s => s.Role is UserRole.Owner or UserRole.Manager).Select(s => s.UserId).ToList();
            if (managers.Count == 0)
                managers = anyone;

            var rng = new Random(3100 + (int)tier);   // a different but repeatable mix per plan

            await SeedFeedbackAsync(db, tier, rng, anyone, managers);

            if (TierFeatures.Has(tier, Feature.Actions))
                await SeedCampaignsAsync(db, tier, rng, managers, campaignRecipients);
        }
        catch (Exception ex)
        {
            // Never stop the API because of demo data.
            Console.WriteLine("Demo feedback/campaigns were not created: " + ex.Message);
        }
    }

    // =============================================================
    // Feedback & Inquiries
    // =============================================================

    private static async Task SeedFeedbackAsync(
        TenantDbContext db, SubscriptionTier tier, Random rng, List<int> anyone, List<int> managers)
    {
        if (await db.CustomerFeedbacks.AnyAsync())
            return;

        int count = tier switch
        {
            SubscriptionTier.Enterprise => 12,
            SubscriptionTier.Small => 8,
            _ => 5
        };
        int walkIns = tier == SubscriptionTier.Enterprise ? 3 : 2;

        var customers = await db.Customers
            .AsNoTracking()
            .Where(c => c.IsActive)
            .OrderBy(c => c.CustomerId)
            .Select(c => new { c.CustomerId, c.FirstName, c.LastName, c.ContactNumber, c.CreatedAt })
            .ToListAsync();

        DateTime now = DateTime.UtcNow;

        var topics = FeedbackSeeds.OrderBy(_ => rng.Next()).Take(count).ToList();

        // Oldest first: the older entries are resolved, then some in progress, the newest still open.
        var dates = Enumerable.Range(0, count)
            .Select(_ => now.AddDays(-rng.Next(1, 60)).AddHours(-rng.Next(0, 10)).AddMinutes(-rng.Next(0, 60)))
            .OrderBy(d => d)
            .ToList();

        int resolved = count / 2;
        int inProgress = (count - resolved + 1) / 2;

        // Walk-ins mostly ask questions: inquiries first, then any other topic if there are too few.
        var walkInSlots = topics
            .Select((t, i) => (t, i))
            .OrderBy(x => x.t.Type == "Inquiry" ? 0 : 1)
            .Select(x => x.i)
            .Take(walkIns)
            .ToHashSet();
        int walkInNo = 0;

        for (int i = 0; i < count; i++)
        {
            var topic = topics[i];
            DateTime created = dates[i];
            string status = i < resolved ? "Resolved" : i < resolved + inProgress ? "In Progress" : "Open";

            // Feedback is only open or acknowledged (FeedbackStatus): it has no In Progress step.
            if (topic.Type == FeedbackStatus.FeedbackType && status == "In Progress")
                status = "Open";

            var entry = new CustomerFeedback
            {
                Type = topic.Type,
                Subject = topic.Subject,
                Message = topic.Message,
                Status = status,
                CreatedAt = created,
                CreatedByUserId = anyone[rng.Next(anyone.Count)]
            };

            // Customers who were already customers when they got in touch.
            var known = customers.Where(c => c.CreatedAt <= created).ToList();

            if (walkInSlots.Contains(i) || known.Count == 0)
            {
                var (name, number) = WalkIns[walkInNo++ % WalkIns.Length];
                entry.ContactName = name;
                entry.ContactNumber = number;
            }
            else
            {
                var c = known[rng.Next(known.Count)];
                entry.CustomerId = c.CustomerId;
                entry.ContactName = $"{c.FirstName} {c.LastName}".Trim();
                entry.ContactNumber = c.ContactNumber;
            }

            if (status == "Resolved")
            {
                DateTime at = created.AddHours(rng.Next(2, 72));
                entry.ResolvedAt = at < now ? at : now;
                entry.ResolvedByUserId = managers[rng.Next(managers.Count)];
                entry.Resolution = topic.Resolution;
            }

            db.CustomerFeedbacks.Add(entry);
        }

        await db.SaveChangesAsync();
    }

    // =============================================================
    // Marketing Campaigns
    // =============================================================

    private sealed record CampaignSeed(
        string Name, string Channel, string Audience, string Message, DateTime CreatedAt, DateTime? SentAt);

    // Audience keys as CampaignsController defines them ("All", "Birthdays", or a CustomerSegments name).
    private const string AllAudience = "All";
    private const string BirthdayAudience = "Birthdays";
    private const string AtRiskAudience = "At Risk";

    private const string ValentineMessage =
        "Hi {FirstName}! Valentine's Day is almost here. Pre-order a dozen roses at {ShopName} before Feb 12 and get " +
        "a free greeting card. Reply to this message or visit us to order.";

    private const string MothersDayMessage =
        "Hi {FirstName}, Mother's Day is this Sunday! Surprise her with fresh lilies, roses or orchids from {ShopName}, " +
        "with same-day delivery. We would love to help you choose.";

    private const string WinBackMessage =
        "Hi {FirstName}, we miss you at {ShopName}! It has been a while since your last visit. Drop by this month " +
        "and enjoy 10% off any bouquet.";

    private const string BirthdayMessage =
        "Happy birthday, {FirstName}! Celebrate with a free single-stem rose on your next visit to {ShopName} this month.";

    private static async Task SeedCampaignsAsync(
        TenantDbContext db, SubscriptionTier tier, Random rng, List<int> managers, CampaignRecipients campaignRecipients)
    {
        if (await db.MarketingCampaigns.AnyAsync())
            return;

        DateTime now = DateTime.UtcNow;
        DateTime valentine = LastBefore(now, 2, 10);     // 9 AM Manila (01:00 UTC)
        DateTime mothersDay = LastBefore(now, 5, 5);
        DateTime winBack = now.AddDays(-12).Date.AddHours(2);

        var seeds = tier == SubscriptionTier.Enterprise
            ? new List<CampaignSeed>
            {
                new("Valentine's Day Roses", "SMS", AllAudience, ValentineMessage, valentine.AddDays(-4), valentine),
                new("Mother's Day Special", "Email", AllAudience, MothersDayMessage, mothersDay.AddDays(-3), mothersDay),
                new("We Miss You", "SMS", AtRiskAudience, WinBackMessage, winBack.AddDays(-2), winBack),
                new("Birthday Greetings", "Facebook", BirthdayAudience, BirthdayMessage, now.AddDays(-3), null)
            }
            : new List<CampaignSeed>
            {
                new("Valentine's Day Roses", "Facebook", AllAudience, ValentineMessage, valentine.AddDays(-4), valentine),
                new("Mother's Day Special", "SMS", AllAudience, MothersDayMessage, mothersDay.AddDays(-3), mothersDay),
                new("We Miss You", "Email", AtRiskAudience, WinBackMessage, now.AddDays(-2), null)
            };

        var joined = await db.Customers
            .AsNoTracking()
            .ToDictionaryAsync(c => c.CustomerId, c => c.CreatedAt);

        foreach (var seed in seeds)
        {
            int author = managers[rng.Next(managers.Count)];

            var campaign = new MarketingCampaign
            {
                Name = seed.Name,
                Message = seed.Message,
                Channel = seed.Channel,
                Audience = seed.Audience,
                Status = "Draft",
                CreatedAt = seed.CreatedAt,
                CreatedByUserId = author
            };

            if (seed.SentAt is DateTime sentAt)
            {
                // Who it went to: the app's audience rules, limited to people who were customers by then.
                var recipients = (await campaignRecipients(seed.Audience, seed.Channel))
                    .Where(id => joined.TryGetValue(id, out var since) && since <= sentAt)
                    .ToList();

                // Like the app: a campaign with nobody to send to stays a draft.
                if (recipients.Count > 0)
                {
                    foreach (int id in recipients)
                        campaign.Recipients.Add(new CampaignRecipient { CustomerId = id });

                    campaign.Status = "Sent";
                    campaign.SentAt = sentAt;
                    campaign.SentByUserId = author;
                    campaign.RecipientCount = recipients.Count;
                }
            }

            db.MarketingCampaigns.Add(campaign);
        }

        await db.SaveChangesAsync();
    }

    /// <summary>The most recent month/day at 01:00 UTC (9 AM Manila) before now.</summary>
    private static DateTime LastBefore(DateTime now, int month, int day)
    {
        var date = new DateTime(now.Year, month, day, 1, 0, 0, DateTimeKind.Utc);
        return date < now ? date : date.AddYears(-1);
    }
}
