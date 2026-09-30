using CRMFlorafern.domain.Entities;
using CRMFlorafern.infrastructure.data;
using Microsoft.EntityFrameworkCore;

namespace CRMFlorafern.api.Analytics;

/// <summary>
/// RFM customer segmentation, used by Business Intelligence and by Marketing Campaign audiences.
///
/// Every customer who has bought gets three scores from 1 (low) to 5 (high), from their real purchases:
///
///   R  Recency    days since the last purchase:        ≤30 → 5, ≤60 → 4, ≤90 → 3, ≤180 → 2, older → 1
///   F  Frequency  purchases in the last 12 months:      8+ → 5, 5-7 → 4, 3-4 → 3, 2 → 2, 0-1 → 1
///   M  Monetary   spend in the last 12 months, ranked against the shop's other buyers:
///                 top 20% → 5, next 20% → 4, ... bottom 20% → 1 (nothing spent this year → 1)
///
/// Monetary is relative to the shop, so "top spender" means the same thing for a shop selling single
/// stems as for one selling ₱5,000 arrangements. Frequency and spend use a 12-month window so that
/// old habits do not keep someone a Champion for ever.
///
/// Segments (the first rule that matches wins):
///   Champions        R≥4, F≥4, M≥4          recent, frequent and among the top spenders
///   Loyal            R≥3, F≥3               buy regularly and recently
///   New & Promising  R≥4                    bought recently, but not often yet
///   At Risk          R=2 and (F≥3 or M≥4)   were frequent or big spenders, quiet for 3-6 months
///   Needs Attention  R≥2                    occasional buyers cooling off (61-180 days)
///   Lost             R=1                    no purchase for over 6 months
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

    /// <summary>What each segment means, in the words shown on the BI screen and campaign audiences.</summary>
    public static readonly (string Name, string Description)[] Descriptions =
    {
        (Champions, "Bought in the last 60 days, 5+ times this year, and among your top spenders"),
        (Loyal, "Buy regularly: 3+ times this year, most recently within 90 days"),
        (Promising, "Bought in the last 60 days, but only once or twice this year so far"),
        (AtRisk, "Were frequent or big spenders, but have not bought for 3-6 months"),
        (NeedsAttention, "Occasional buyers who have gone quiet for 2-6 months"),
        (Lost, "No purchase in over 6 months")
    };

    public static string DescriptionOf(string segment) =>
        Descriptions.FirstOrDefault(d => d.Name == segment).Description ?? string.Empty;

    /// <summary>A customer's RFM scores (1-5 each), the numbers behind them, and their segment.</summary>
    public sealed record Rfm(
        int R, int F, int M,
        int RecencyDays, int PurchasesThisYear, decimal SpendThisYear,
        string Segment);

    public static int RecencyScore(int days) =>
        days <= 30 ? 5 : days <= 60 ? 4 : days <= 90 ? 3 : days <= 180 ? 2 : 1;

    public static int FrequencyScore(int purchasesThisYear) =>
        purchasesThisYear >= 8 ? 5 : purchasesThisYear >= 5 ? 4 : purchasesThisYear >= 3 ? 3 : purchasesThisYear == 2 ? 2 : 1;

    public static string SegmentOf(int r, int f, int m) =>
        r >= 4 && f >= 4 && m >= 4 ? Champions
        : r >= 3 && f >= 3 ? Loyal
        : r >= 4 ? Promising
        : r == 2 && (f >= 3 || m >= 4) ? AtRisk
        : r >= 2 ? NeedsAttention
        : Lost;

    /// <summary>
    /// Scores every customer who appears in the sales. Pass all of a shop's (or a branch's) sales:
    /// recency uses the latest purchase ever; frequency and spend only count the last 12 months.
    /// </summary>
    public static Dictionary<int, Rfm> Classify(
        IEnumerable<(int CustomerId, DateTime Date, decimal Total)> sales, DateTime nowUtc)
    {
        DateTime yearAgo = nowUtc.AddDays(-365);

        var perCustomer = sales
            .GroupBy(s => s.CustomerId)
            .Select(g => new
            {
                CustomerId = g.Key,
                Last = g.Max(s => s.Date),
                Purchases = g.Count(s => s.Date >= yearAgo),
                Spend = g.Where(s => s.Date >= yearAgo).Sum(s => s.Total)
            })
            .ToList();

        // Monetary: rank this year's spenders against each other (equal spend = equal score).
        var spends = perCustomer.Where(c => c.Spend > 0).Select(c => c.Spend).OrderBy(x => x).ToList();

        int MonetaryScore(decimal spend)
        {
            if (spend <= 0 || spends.Count == 0)
                return 1;

            int lower = LowerBound(spends, spend);   // how many spent less
            return Math.Min(5, 1 + lower * 5 / spends.Count);
        }

        return perCustomer.ToDictionary(c => c.CustomerId, c =>
        {
            int days = Math.Max(0, (int)(nowUtc - c.Last).TotalDays);
            int r = RecencyScore(days);
            int f = FrequencyScore(c.Purchases);
            int m = MonetaryScore(c.Spend);

            return new Rfm(r, f, m, days, c.Purchases, c.Spend, SegmentOf(r, f, m));
        });
    }

    /// <summary>The segment of every customer of the current shop who has bought at least once (all branches).</summary>
    public static async Task<Dictionary<int, string>> ForShopAsync(TenantDbContext db)
    {
        var sales = await db.SalesTransactions
            .NotVoided()
            .AsNoTracking()
            .Select(s => new { s.CustomerId, s.TransactionDate, s.TotalAmount })
            .ToListAsync();

        return Classify(sales.Select(s => (s.CustomerId, s.TransactionDate, s.TotalAmount)), DateTime.UtcNow)
            .ToDictionary(x => x.Key, x => x.Value.Segment);
    }

    /// <summary>Index of the first element not smaller than value, in an ascending list.</summary>
    private static int LowerBound(List<decimal> sorted, decimal value)
    {
        int lo = 0, hi = sorted.Count;
        while (lo < hi)
        {
            int mid = (lo + hi) / 2;
            if (sorted[mid] < value) lo = mid + 1;
            else hi = mid;
        }
        return lo;
    }
}
