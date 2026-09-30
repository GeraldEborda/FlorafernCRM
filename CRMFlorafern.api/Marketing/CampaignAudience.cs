using CRMFlorafern.api.Analytics;
using CRMFlorafern.api.Time;
using CRMFlorafern.infrastructure.data;
using Microsoft.EntityFrameworkCore;

namespace CRMFlorafern.api.Marketing;

/// <summary>
/// Who a marketing campaign reaches: active customers of the current shop who agreed to marketing, in the
/// campaign's audience ("All", "Birthdays" this month, or a customer segment such as "At Risk"), and whom the
/// channel can reach (a number for SMS, an email address for Email). Used by CampaignsController and by the
/// demo EngagementSeeder, so both apply the same rules.
/// </summary>
public static class CampaignAudience
{
    public const string All = "All";
    public const string Birthdays = "Birthdays";

    public sealed record Member(int CustomerId, string FirstName, string LastName, string ContactNumber, string Email);

    /// <summary>The shop's consenting customers, segments and this month's birthdays, loaded once.</summary>
    public sealed class Snapshot
    {
        private readonly List<Member> _members;
        private readonly Dictionary<int, string> _segments;
        private readonly HashSet<int> _birthdays;

        internal Snapshot(List<Member> members, Dictionary<int, string> segments, HashSet<int> birthdays)
        {
            _members = members;
            _segments = segments;
            _birthdays = birthdays;
        }

        public List<Member> Filter(string audience, string channel)
        {
            IEnumerable<Member> query = audience switch
            {
                All => _members,
                Birthdays => _members.Where(m => _birthdays.Contains(m.CustomerId)),
                _ => _members.Where(m => _segments.TryGetValue(m.CustomerId, out var s) && s == audience)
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
    }

    /// <summary>Loads everything Filter needs for the shop selected in ITenantContext.</summary>
    public static async Task<Snapshot> LoadAsync(TenantDbContext db) =>
        new(await ConsentingCustomersAsync(db), await CustomerSegments.ForShopAsync(db), await BirthdayCustomerIdsAsync(db));

    /// <summary>Active customers who agreed to marketing. Nobody else is ever included.</summary>
    private static Task<List<Member>> ConsentingCustomersAsync(TenantDbContext db) =>
        db.Customers
            .AsNoTracking()
            .Where(c => c.IsActive && c.Preference != null && c.Preference.MarketingConsent)
            .Select(c => new Member(c.CustomerId, c.FirstName, c.LastName, c.ContactNumber, c.Email))
            .ToListAsync();

    private static async Task<HashSet<int>> BirthdayCustomerIdsAsync(TenantDbContext db)
    {
        int month = ShopClock.Now.Month;   // local (Manila) month

        return (await db.CustomerOccasions
                .AsNoTracking()
                .Where(o => o.OccasionType == "Birthday" && o.OccasionDate.Month == month)
                .Select(o => o.CustomerId)
                .ToListAsync())
            .ToHashSet();
    }
}
