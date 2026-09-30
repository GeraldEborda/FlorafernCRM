using System.Globalization;
using CRMFlorafern.api.Time;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.domain.Entities;
using CRMFlorafern.domain.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRMFlorafern.api.Controllers;

/// <summary>
/// Platform Reports for the Super Admin. They return the same shape as the shops' reports
/// (ReportResultDto: summary + table), so the same print / PDF pages are used.
///
///   GET  api/admin/reports/shops-and-plans?from=2026-01-01&amp;to=2026-09-30
///   shops-and-plans, subscription-revenue, expiring-subscriptions, sales-per-shop
///   POST api/admin/reports/{key}/exported?from=&amp;to=     (audit log: the report was exported)
///
/// As everywhere in this controller: totals per shop only, never individual customers.
/// </summary>
public partial class AdminController
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Subscriptions ending within this many days count as "expiring" (as on Platform BI).</summary>
    private const int ExpiringDays = 30;

    /// <summary>Report key -> title, and whether the chosen period changes the report.</summary>
    private static readonly Dictionary<string, (string Title, bool UsesPeriod)> PlatformReports = new()
    {
        ["shops-and-plans"] = ("Shops and Plans", false),
        ["subscription-revenue"] = ("Subscription Revenue by Month", true),
        ["expiring-subscriptions"] = ("Expiring and Expired Subscriptions", false),
        ["sales-per-shop"] = ("Sales Summary per Shop", true)
    };

    [HttpGet("reports/{key}")]
    public async Task<ActionResult<ReportResultDto>> GetPlatformReport(
        string key,
        [FromQuery] DateTime from,
        [FromQuery] DateTime to)
    {
        key = key.ToLowerInvariant();

        if (!PlatformReports.TryGetValue(key, out var info))
            return NotFound(new { message = "Unknown report." });

        if (ValidatePeriod(ref from, ref to) is string error)
            return BadRequest(new { message = error });

        ReportResultDto report = key switch
        {
            "shops-and-plans" => await ShopsAndPlansAsync(),
            "subscription-revenue" => await SubscriptionRevenueAsync(from, to),
            "expiring-subscriptions" => await ExpiringSubscriptionsAsync(),
            _ => await SalesPerShopAsync(from, to)
        };

        report.Title = info.Title;
        report.Subtitle = info.UsesPeriod ? Period(from, to) : $"As of {ShopClock.Today:MMM d, yyyy}";

        return Ok(report);
    }

    /// <summary>Called by the app after it saved a report as PDF.</summary>
    [HttpPost("reports/{key}/exported")]
    public async Task<IActionResult> LogPlatformReportExported(
        string key,
        [FromQuery] DateTime from,
        [FromQuery] DateTime to)
    {
        if (!PlatformReports.TryGetValue(key.ToLowerInvariant(), out var info))
            return NotFound(new { message = "Unknown report." });

        string period = info.UsesPeriod && ValidatePeriod(ref from, ref to) == null ? $" ({Period(from, to)})" : string.Empty;

        await _audit.LogAsync(AuditActions.ReportExported,
            $"Exported Platform report \"{info.Title}\"{period} as PDF.", "Report");

        return NoContent();
    }

    // =============================================================
    // 1. Shops and plans
    // =============================================================

    private async Task<ReportResultDto> ShopsAndPlansAsync()
    {
        var tenants = await _db.Tenants.AsNoTracking().OrderBy(t => t.Name).ToListAsync();
        var branches = await PerShopAsync(shop => shop.Branches.CountAsync());   // counted in each shop's database
        var owners = await OwnerNamesAsync();
        var current = await CurrentSubscriptions().Include(s => s.Tenant).AsNoTracking().ToListAsync();

        return new ReportResultDto
        {
            Stats = new List<ReportStatDto>
            {
                Stat("Shops", Count(tenants.Count)),
                Stat("Active Shops", Count(tenants.Count(t => t.IsActive))),
                Stat("Branches", Count(tenants.Sum(t => branches.GetValueOrDefault(t.TenantId)))),
                Stat("Monthly Subscription Revenue", Money(MonthlyRecurringRevenue(current)))
            },
            Columns = new List<ReportColumnDto>
            {
                Col("Shop"), Col("Plan"), Col("Status"), Col("Owner"), Col("Branches", true), Col("Created")
            },
            Rows = tenants.Select(t => new List<string>
            {
                t.Name,
                t.Tier.ToString(),
                t.IsActive ? "Active" : "Deactivated",
                owners.GetValueOrDefault(t.TenantId, "-"),
                Count(branches.GetValueOrDefault(t.TenantId)),
                ShopClock.ToLocal(t.CreatedAt).ToString("yyyy-MM-dd", Inv)
            }).ToList(),
            Note = "Every shop as of today, so the date range does not change this report. " +
                   "Monthly Subscription Revenue is the same figure as on Platform BI."
        };
    }

    // =============================================================
    // 2. Subscription revenue by month
    // =============================================================

    private async Task<ReportResultDto> SubscriptionRevenueAsync(DateTime from, DateTime to)
    {
        DateTime nowUtc = DateTime.UtcNow;
        DateTime thisMonth = ShopClock.MonthStart();

        var subscriptions = await _db.Subscriptions
            .Include(s => s.Tenant)
            .AsNoTracking()
            .ToListAsync();

        var tiers = Enum.GetValues<SubscriptionTier>();
        var rows = new List<List<string>>();
        decimal total = 0m;
        int months = 0;

        // Months that have not started yet have no revenue to report.
        for (DateTime month = new DateTime(from.Year, from.Month, 1); month <= to && month <= thisMonth; month = month.AddMonths(1))
        {
            List<Subscription> inEffect;

            if (month == thisMonth)
            {
                // Today's figure: exactly the Monthly Recurring Revenue on Platform BI.
                inEffect = subscriptions
                    .Where(s => s.Status == "Active" && (s.EndDate == null || s.EndDate >= nowUtc) && s.Tenant!.IsActive)
                    .ToList();
            }
            else
            {
                // A changed, cancelled or lapsed subscription has its end date set, so the dates alone decide.
                DateTime monthEnd = ShopClock.ToUtc(month.AddMonths(1));
                inEffect = subscriptions
                    .Where(s => s.StartDate < monthEnd && (s.EndDate == null || s.EndDate >= monthEnd))
                    .ToList();
            }

            decimal revenue = inEffect.Sum(s => s.MonthlyFee);
            total += revenue;
            months++;

            var row = new List<string> { month.ToString("MMM yyyy", Inv), Count(inEffect.Count) };
            row.AddRange(tiers.Select(tier => Money(inEffect.Where(s => s.Tier == tier).Sum(s => s.MonthlyFee))));
            row.Add(Money(revenue));
            rows.Add(row);
        }

        var columns = new List<ReportColumnDto> { Col("Month"), Col("Subscriptions", true) };
        columns.AddRange(tiers.Select(tier => Col(tier.ToString(), true)));
        columns.Add(Col("Revenue", true));

        return new ReportResultDto
        {
            Stats = new List<ReportStatDto>
            {
                Stat("Months", Count(months)),
                Stat("Subscription Revenue", Money(total)),
                Stat("Average per Month", Money(months > 0 ? total / months : 0m)),
                Stat("Current Monthly Revenue", Money(MonthlyRecurringRevenue(subscriptions)))
            },
            Columns = columns,
            Rows = rows,
            Note = "Each month adds up the monthly fees of the subscriptions in effect at the end of that month. " +
                   "The current month is as of today and counts active shops only - the Monthly Recurring Revenue on Platform BI."
        };
    }

    // =============================================================
    // 3. Expiring and expired subscriptions
    // =============================================================

    private async Task<ReportResultDto> ExpiringSubscriptionsAsync()
    {
        DateTime nowUtc = DateTime.UtcNow;

        var tenants = await _db.Tenants.AsNoTracking().OrderBy(t => t.Name).ToListAsync();

        var perTenant = (await _db.Subscriptions.AsNoTracking().ToListAsync())
            .GroupBy(s => s.TenantId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var lines = new List<(int Order, DateTime? End, string Status, decimal Fee, List<string> Cells)>();

        foreach (var t in tenants)
        {
            var all = perTenant.GetValueOrDefault(t.TenantId) ?? new List<Subscription>();

            // The shop's subscription in effect now; otherwise the one that ended last.
            var current = all.FirstOrDefault(s => s.Status == "Active" && (s.EndDate == null || s.EndDate >= nowUtc));
            var sub = current ?? all.OrderByDescending(x => x.EndDate ?? x.StartDate).FirstOrDefault();

            string status;
            string when;

            if (sub == null)
            {
                status = "No subscription";
                when = "-";
            }
            else if (current != null)
            {
                if (sub.EndDate is not DateTime end || end > nowUtc.AddDays(ExpiringDays))
                    continue;   // not ending soon: not in this report

                int days = (int)Math.Ceiling((end - nowUtc).TotalDays);
                status = "Expiring";
                when = days <= 1 ? "Ends within a day" : $"Ends in {days} days";
            }
            else
            {
                int days = sub.EndDate is DateTime ended ? Math.Max(0, (int)(nowUtc - ended).TotalDays) : 0;
                status = SubscriptionStatus.Of(sub.Status, sub.EndDate) == "Cancelled" ? "Cancelled" : "Expired";
                when = days == 0 ? "Ended today" : $"Ended {days} day{(days == 1 ? "" : "s")} ago";
            }

            lines.Add((status == "Expiring" ? 0 : 1, sub?.EndDate, status, sub?.MonthlyFee ?? 0m, new List<string>
            {
                t.Name,
                sub?.Tier.ToString() ?? t.Tier.ToString(),
                t.IsActive ? "Active" : "Deactivated",
                status,
                sub?.EndDate is DateTime e ? ShopClock.ToLocal(e).ToString("yyyy-MM-dd", Inv) : "-",
                when,
                sub != null ? Money(sub.MonthlyFee) : "-"
            }));
        }

        // Expiring first (soonest first), then the ended ones (most recent first).
        var ordered = lines
            .OrderBy(l => l.Order)
            .ThenBy(l => l.Order == 0 ? l.End : null)
            .ThenByDescending(l => l.Order == 1 ? l.End : null)
            .ToList();

        return new ReportResultDto
        {
            Stats = new List<ReportStatDto>
            {
                Stat($"Expiring in {ExpiringDays} Days", Count(lines.Count(l => l.Status == "Expiring"))),
                Stat("Expired", Count(lines.Count(l => l.Status == "Expired"))),
                Stat("Cancelled", Count(lines.Count(l => l.Status == "Cancelled"))),
                Stat("Monthly Fees Expiring", Money(lines.Where(l => l.Status == "Expiring").Sum(l => l.Fee)))
            },
            Columns = new List<ReportColumnDto>
            {
                Col("Shop"), Col("Plan"), Col("Shop Status"), Col("Subscription"), Col("End Date"), Col("When"), Col("Fee / Month", true)
            },
            Rows = ordered.Select(l => l.Cells).ToList(),
            Note = $"Shops whose subscription ends within {ExpiringDays} days, and shops with no subscription in effect " +
                   "(these cannot sign in). As of today, so the date range does not change this report."
        };
    }

    // =============================================================
    // 4. Sales summary per shop
    // =============================================================

    private async Task<ReportResultDto> SalesPerShopAsync(DateTime from, DateTime to)
    {
        // The chosen days are local (Manila) days.
        DateTime fromUtc = ShopClock.ToUtc(from);
        DateTime toUtc = ShopClock.ToUtc(to.AddDays(1));

        var tenants = await _db.Tenants.AsNoTracking().ToListAsync();

        // Count and total of the period's sales, from each shop's own database.
        var sales = await PerShopAsync(async shop =>
        {
            var inPeriod = shop.SalesTransactions
                .NotVoided()
                .Where(s => s.TransactionDate >= fromUtc && s.TransactionDate < toUtc);

            return new { Count = await inPeriod.CountAsync(), Total = await inPeriod.SumAsync(s => (decimal?)s.TotalAmount) ?? 0m };
        });

        var rows = tenants
            .Select(t => new
            {
                Tenant = t,
                Count = sales.TryGetValue(t.TenantId, out var s) ? s.Count : 0,
                Total = sales.TryGetValue(t.TenantId, out var s2) ? s2.Total : 0m
            })
            .OrderByDescending(x => x.Total)
            .ThenBy(x => x.Tenant.Name)
            .ToList();

        decimal total = rows.Sum(r => r.Total);
        int count = rows.Sum(r => r.Count);
        int withSales = rows.Count(r => r.Count > 0);

        return new ReportResultDto
        {
            Stats = new List<ReportStatDto>
            {
                Stat("Shops with Sales", $"{Count(withSales)} of {Count(rows.Count)}"),
                Stat("Transactions", Count(count)),
                Stat("Total Sales", Money(total)),
                Stat("Average per Sale", Money(count > 0 ? total / count : 0m))
            },
            Columns = new List<ReportColumnDto>
            {
                Col("Shop"), Col("Plan"), Col("Status"), Col("Transactions", true),
                Col("Total Sales", true), Col("Average Sale", true), Col("Share", true)
            },
            Rows = rows.Select(r => new List<string>
            {
                r.Tenant.Name,
                r.Tenant.Tier.ToString(),
                r.Tenant.IsActive ? "Active" : "Deactivated",
                Count(r.Count),
                Money(r.Total),
                Money(r.Count > 0 ? r.Total / r.Count : 0m),
                (total > 0 ? (double)(r.Total / total) * 100 : 0).ToString("0.#", Inv) + "%"
            }).ToList(),
            Note = "Sales recorded in this period, per shop. Voided sales are not counted. Shops without sales are listed with zero."
        };
    }

    // =============================================================
    // report helpers
    // =============================================================

    /// <summary>Same rule as Platform BI: the current subscriptions of the active shops.</summary>
    private static decimal MonthlyRecurringRevenue(IEnumerable<Subscription> subscriptions)
    {
        DateTime now = DateTime.UtcNow;

        return subscriptions
            .Where(s => s.Status == "Active" && (s.EndDate == null || s.EndDate >= now) && s.Tenant!.IsActive)
            .Sum(s => s.MonthlyFee);
    }

    /// <summary>Each shop's Owner, e.g. "Grace Tan (small.owner)".</summary>
    private async Task<Dictionary<int, string>> OwnerNamesAsync() =>
        (await _db.Users.AsNoTracking()
            .Where(u => u.TenantId != null && u.Role == UserRole.Owner)
            .OrderBy(u => u.UserId)
            .Select(u => new { TenantId = u.TenantId!.Value, u.FirstName, u.LastName, u.Username })
            .ToListAsync())
        .GroupBy(u => u.TenantId)
        .ToDictionary(g => g.Key, g => $"{$"{g.First().FirstName} {g.First().LastName}".Trim()} ({g.First().Username})");

    /// <summary>Trims the dates to whole days; returns what is wrong with the period, or null.</summary>
    private static string? ValidatePeriod(ref DateTime from, ref DateTime to)
    {
        if (from == default || to == default)
            return "Please choose a start and end date.";

        from = from.Date;
        to = to.Date;

        if (to < from)
            return "The end date must be on or after the start date.";

        if ((to - from).TotalDays > 366 * 5)
            return "Please choose a period of 5 years or less.";

        return null;
    }

    private static string Period(DateTime from, DateTime to) => $"{from:MMM d, yyyy} - {to:MMM d, yyyy}";

    private static ReportStatDto Stat(string label, string value) => new() { Label = label, Value = value };

    private static ReportColumnDto Col(string header, bool right = false) =>
        new() { Header = header, RightAligned = right };

    private static string Money(decimal value) => "₱" + value.ToString("N2", Inv);

    private static string Count(int value) => value.ToString("N0", Inv);
}
