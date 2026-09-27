using CRMFlorafern.infrastructure.data;
using Microsoft.EntityFrameworkCore;

namespace CRMFlorafern.api.Analytics;

/// <summary>
/// The customer segments used by Business Intelligence and by Marketing Campaign audiences,
/// based on how recently (recency) and how often (frequency) a customer buys.
/// </summary>
public static class CustomerSegments
{
    public const string Champions = "Champions";
    public const string Loyal = "Loyal";
    public const string Promising = "New & Promising";
    public const string AtRisk = "At Risk";
    public const string NeedsAttention = "Needs Attention";
    public const string Lost = "Lost";

    public static readonly string[] All = { Champions, Loyal, Promising, AtRisk, NeedsAttention, Lost };

    public static string Of(int recencyDays, int frequency)
    {
        if (recencyDays <= 45 && frequency >= 5) return Champions;
        if (recencyDays <= 90 && frequency >= 3) return Loyal;
        if (recencyDays <= 90) return Promising;
        if (recencyDays <= 180 && frequency >= 2) return AtRisk;
        if (recencyDays <= 180) return NeedsAttention;
        return Lost;
    }

    /// <summary>The segment of every customer of the current shop who has bought at least once (all branches).</summary>
    public static async Task<Dictionary<int, string>> ForShopAsync(CrmDbContext db)
    {
        DateTime now = DateTime.UtcNow;

        var stats = await db.SalesTransactions
            .AsNoTracking()
            .GroupBy(s => s.CustomerId)
            .Select(g => new { CustomerId = g.Key, Count = g.Count(), Last = g.Max(s => s.TransactionDate) })
            .ToListAsync();

        return stats.ToDictionary(
            s => s.CustomerId,
            s => Of(Math.Max(0, (int)(now - s.Last).TotalDays), s.Count));
    }
}
