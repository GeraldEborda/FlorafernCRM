using System.Globalization;
using CRMFlorafern.api.Analytics;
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
/// Business intelligence for the Owner and Manager: analytics + recommended customer-retention actions.
/// Every action carries the numbers ("basis") that justify it.
/// Place in: CRMFlorafern.api/Controllers/BusinessIntelligenceController.cs
/// </summary>
[ApiController]
[Route("api/bi")]
[SessionAuth(UserRole.Owner, UserRole.Manager)]
[RequireFeature(Feature.BusinessIntelligence)]   // Small and Enterprise plans (retention actions come with it)
public class BusinessIntelligenceController : ControllerBase
{
    // Shared with Marketing Campaign audiences (CustomerSegments).
    private const string Champions = CustomerSegments.Champions;
    private const string Loyal = CustomerSegments.Loyal;
    private const string Promising = CustomerSegments.Promising;
    private const string AtRisk = CustomerSegments.AtRisk;
    private const string NeedsAttention = CustomerSegments.NeedsAttention;
    private const string Lost = CustomerSegments.Lost;

    private readonly CrmDbContext _db;
    private readonly ITenantContext _tenant;

    public BusinessIntelligenceController(CrmDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    private sealed class SaleRow
    {
        public int CustomerId { get; init; }
        public DateTime Date { get; init; }
        public decimal Total { get; init; }
        public decimal Remaining { get; init; }
        public string Method { get; init; } = string.Empty;
    }

    private sealed class CustStat
    {
        public int CustomerId { get; init; }
        public int Frequency { get; init; }
        public decimal Monetary { get; init; }
        public DateTime First { get; init; }
        public DateTime Last { get; init; }
        public int RecencyDays { get; init; }
        public double AvgGapDays { get; init; }
        public decimal AvgOrder { get; init; }
    }

    [HttpGet("summary")]
    public async Task<ActionResult<BiSummaryDto>> GetSummary([FromQuery] int? branchId)
    {
        DateTime now = DateTime.UtcNow;
        DateTime windowStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(-11);

        // ---------------------------------------------------------
        // raw data (a few hundred rows - fine to analyse in memory)
        // ---------------------------------------------------------

        // Analyse one branch's sales (staff assigned to a branch: always their branch) or the whole shop.
        var saleRows = await _db.SalesTransactions
            .NotVoided()
            .InBranch(BranchScope.Resolve(_tenant, branchId))
            .AsNoTracking()
            .Select(s => new
            {
                s.CustomerId,
                s.TransactionDate,
                s.TotalAmount,
                s.RemainingBalance,
                s.PaymentMethod
            })
            .ToListAsync();

        var sales = saleRows
            .Select(s => new SaleRow
            {
                CustomerId = s.CustomerId,
                Date = s.TransactionDate,
                Total = s.TotalAmount,
                Remaining = s.RemainingBalance,
                Method = NormalizeMethod(s.PaymentMethod)
            })
            .ToList();

        var customers = await _db.Customers
            .AsNoTracking()
            .Select(c => new
            {
                c.CustomerId,
                c.FirstName,
                c.LastName,
                c.ContactNumber,
                c.OutstandingBalance
            })
            .ToListAsync();

        var nameOf = customers.ToDictionary(c => c.CustomerId, c => $"{c.FirstName} {c.LastName}".Trim());
        var contactOf = customers.ToDictionary(c => c.CustomerId, c => c.ContactNumber ?? string.Empty);

        // ---------------------------------------------------------
        // per-customer statistics (recency, frequency, monetary)
        // ---------------------------------------------------------

        var stats = sales
            .GroupBy(s => s.CustomerId)
            .Select(g =>
            {
                var ordered = g.OrderBy(x => x.Date).ToList();
                int frequency = ordered.Count;
                DateTime first = ordered.First().Date;
                DateTime last = ordered.Last().Date;
                decimal money = ordered.Sum(x => x.Total);

                return new CustStat
                {
                    CustomerId = g.Key,
                    Frequency = frequency,
                    Monetary = money,
                    First = first,
                    Last = last,
                    RecencyDays = Math.Max(0, (int)(now - last).TotalDays),
                    AvgGapDays = frequency > 1 ? (last - first).TotalDays / (frequency - 1) : 0,
                    AvgOrder = frequency > 0 ? money / frequency : 0m
                };
            })
            .ToList();

        // ---------------------------------------------------------
        // headline numbers (last 12 months)
        // ---------------------------------------------------------

        var windowSales = sales.Where(s => s.Date >= windowStart).ToList();
        decimal revenue = windowSales.Sum(s => s.Total);
        int orders = windowSales.Count;

        decimal rev30 = sales.Where(s => s.Date > now.AddDays(-30)).Sum(s => s.Total);
        decimal prev30 = sales.Where(s => s.Date > now.AddDays(-60) && s.Date <= now.AddDays(-30)).Sum(s => s.Total);

        var lastBuyers = sales.Where(s => s.Date > now.AddDays(-90)).Select(s => s.CustomerId).ToHashSet();
        var priorBuyers = sales
            .Where(s => s.Date > now.AddDays(-180) && s.Date <= now.AddDays(-90))
            .Select(s => s.CustomerId)
            .ToHashSet();

        double retention = priorBuyers.Count > 0
            ? priorBuyers.Count(id => lastBuyers.Contains(id)) * 100.0 / priorBuyers.Count
            : 0;

        double repeatRate = stats.Count > 0
            ? stats.Count(s => s.Frequency >= 2) * 100.0 / stats.Count
            : 0;

        // ---------------------------------------------------------
        // monthly revenue (12 months)
        // ---------------------------------------------------------

        var monthly = new List<BiMonthDto>();

        for (int i = 0; i < 12; i++)
        {
            DateTime m = windowStart.AddMonths(i);
            var inMonth = windowSales.Where(s => s.Date.Year == m.Year && s.Date.Month == m.Month).ToList();

            monthly.Add(new BiMonthDto
            {
                Label = m.ToString("MMM yy", CultureInfo.InvariantCulture),
                Revenue = inMonth.Sum(s => s.Total),
                Orders = inMonth.Count
            });
        }

        // ---------------------------------------------------------
        // customer segments
        // ---------------------------------------------------------

        // RFM scores from these same sales (recency, 12-month frequency, 12-month spend ranked in the shop).
        var rfm = CustomerSegments.Classify(sales.Select(s => (s.CustomerId, s.Date, s.Total)), now);
        string SegmentOf(CustStat s) => rfm[s.CustomerId].Segment;

        decimal allRevenue = stats.Sum(s => s.Monetary);

        var segments = CustomerSegments.Descriptions
            .Select(info =>
            {
                var members = stats.Where(s => SegmentOf(s) == info.Name).ToList();
                decimal segRevenue = members.Sum(s => s.Monetary);

                return new BiSegmentDto
                {
                    Name = info.Name,
                    Description = info.Description,
                    Customers = members.Count,
                    Revenue = segRevenue,
                    CustomerSharePercent = stats.Count > 0 ? members.Count * 100.0 / stats.Count : 0,
                    RevenueSharePercent = allRevenue > 0 ? (double)(segRevenue / allRevenue) * 100.0 : 0
                };
            })
            .ToList();

        // ---------------------------------------------------------
        // top products + payment mix
        // ---------------------------------------------------------

        // The lines of the same sales as above (selected branch, not voided), as Reports' Sales by product does.
        var scopedSales = _db.SalesTransactions
            .NotVoided()
            .InBranch(BranchScope.Resolve(_tenant, branchId));

        var productRows = await (
                from d in _db.SalesDetails.AsNoTracking()
                join s in scopedSales on d.SalesTransactionId equals s.SalesTransactionId
                group d by d.ProductId into g
                select new
                {
                    ProductId = g.Key,
                    Quantity = g.Sum(d => d.Quantity),
                    Revenue = g.Sum(d => d.Subtotal)
                })
            .OrderByDescending(x => x.Revenue)
            .Take(8)
            .ToListAsync();

        var productIds = productRows.Select(p => p.ProductId).ToList();

        var productNames = await _db.Products
            .AsNoTracking()
            .Where(p => productIds.Contains(p.ProductId))
            .Select(p => new { p.ProductId, p.ProductName })
            .ToListAsync();

        var topProducts = productRows
            .Select(p => new BiProductDto
            {
                Name = productNames.FirstOrDefault(n => n.ProductId == p.ProductId)?.ProductName ?? "Product",
                Quantity = p.Quantity,
                Revenue = p.Revenue
            })
            .ToList();

        var paymentMix = sales
            .GroupBy(s => s.Method)
            .Select(g => new BiPaymentDto
            {
                Method = g.Key,
                Count = g.Count(),
                Amount = g.Sum(x => x.Total),
                SharePercent = sales.Count > 0 ? g.Count() * 100.0 / sales.Count : 0
            })
            .OrderByDescending(p => p.Count)
            .ToList();

        // ---------------------------------------------------------
        // retention actions
        // ---------------------------------------------------------

        ActionCustomerDto Row(CustStat s, string note) => new()
        {
            CustomerId = s.CustomerId,
            Name = nameOf.TryGetValue(s.CustomerId, out var n) ? n : "Customer",
            Contact = contactOf.TryGetValue(s.CustomerId, out var c) ? c : string.Empty,
            DaysSinceLastPurchase = s.RecencyDays,
            Purchases = s.Frequency,
            TotalSpent = s.Monetary,
            Note = note
        };

        var actions = new List<RetentionActionDto>();

        // 1. Win back "At Risk" customers -------------------------------------------------
        var atRisk = stats.Where(s => SegmentOf(s) == AtRisk).OrderByDescending(s => s.Monetary).ToList();

        if (atRisk.Count > 0)
        {
            decimal stake = atRisk.Sum(s => s.AvgOrder);

            actions.Add(new RetentionActionDto
            {
                Key = "win-back",
                Title = "Win back customers who went quiet",
                Priority = atRisk.Count >= 5 || stake >= 5000m ? "High" : "Medium",
                Basis =
                    $"{atRisk.Count} customers bought {atRisk.Average(s => s.Frequency):0.#} times on average and " +
                    $"normally return about every {atRisk.Average(s => s.AvgGapDays):0} days, but none has bought for " +
                    $"over 90 days (currently {atRisk.Average(s => s.RecencyDays):0} days on average). " +
                    $"Together they spent {Peso(atRisk.Sum(s => s.Monetary))} with the shop.",
                Recommendation =
                    "Send a personal win-back message with a small offer (for example 10% off or a free vase) " +
                    "within the next 7 days, starting with the biggest spenders.",
                SuggestedMessage =
                    "Hi {FirstName}, it has been a while since your last order at {ShopName}. We would love to see you " +
                    "again - enjoy 10% off your next bouquet this month. Just reply to reserve your flowers.",
                RevenueAtStake = stake,
                TargetCount = atRisk.Count,
                Customers = atRisk.Take(40)
                    .Select(s => Row(s, $"Usually buys every {s.AvgGapDays:0} days; last order {s.RecencyDays} days ago"))
                    .ToList()
            });
        }

        // 2. Reward Champions ---------------------------------------------------------------
        var champions = stats.Where(s => SegmentOf(s) == Champions).OrderByDescending(s => s.Monetary).ToList();

        if (champions.Count > 0)
        {
            decimal champRevenue = champions.Sum(s => s.Monetary);

            actions.Add(new RetentionActionDto
            {
                Key = "reward-champions",
                Title = "Reward and protect your best customers",
                Priority = "Medium",
                Basis =
                    $"{champions.Count} Champions ({champions.Count * 100.0 / stats.Count:0}% of buying customers) " +
                    $"generate {(allRevenue > 0 ? (double)(champRevenue / allRevenue) * 100.0 : 0):0}% of all revenue " +
                    $"({Peso(champRevenue)}) and buy about every {champions.Average(s => s.AvgGapDays):0} days. " +
                    "Losing even a few of them would hurt sales more than anything else.",
                Recommendation =
                    "Thank them with a loyalty reward (a free stem rose or early access to occasion arrangements) " +
                    "and ask them to refer a friend.",
                SuggestedMessage =
                    "Hi {FirstName}, thank you for being one of our most loyal customers at {ShopName}! " +
                    "Please enjoy a free stem rose with your next order - just mention this message.",
                RevenueAtStake = champRevenue,
                TargetCount = champions.Count,
                Customers = champions.Take(40)
                    .Select(s => Row(s, $"{s.Frequency} orders, average {Peso(s.AvgOrder)}"))
                    .ToList()
            });
        }

        // 3. Turn one-time buyers into repeat buyers --------------------------------------------
        var onceBuyers = stats.Where(s => s.Frequency == 1 && s.RecencyDays >= 10 && s.RecencyDays <= 60).ToList();

        if (onceBuyers.Count > 0)
        {
            var repeaters = stats.Where(s => s.Frequency >= 2).ToList();
            var singles = stats.Where(s => s.Frequency == 1).ToList();
            decimal avgRepeat = repeaters.Count > 0 ? repeaters.Average(s => s.Monetary) : 0m;
            decimal avgSingle = singles.Count > 0 ? singles.Average(s => s.Monetary) : 0m;

            actions.Add(new RetentionActionDto
            {
                Key = "second-purchase",
                Title = "Encourage a second purchase",
                Priority = "Medium",
                Basis =
                    $"{singles.Count * 100.0 / stats.Count:0}% of buying customers have purchased only once. " +
                    $"Customers who came back spent {Peso(avgRepeat)} on average, compared with {Peso(avgSingle)} for one-time buyers. " +
                    $"These {onceBuyers.Count} customers are 10-60 days past their first order.",
                Recommendation =
                    "Send a thank-you message with a small reason to return (for example a free greeting card on the next order).",
                SuggestedMessage =
                    "Hi {FirstName}, thank you for ordering from {ShopName}! Come back within 30 days and get a free " +
                    "greeting card with your next bouquet.",
                RevenueAtStake = onceBuyers.Sum(s => s.AvgOrder),
                TargetCount = onceBuyers.Count,
                Customers = onceBuyers.OrderBy(s => s.RecencyDays).Take(40)
                    .Select(s => Row(s, $"One order of {Peso(s.Monetary)}, {s.RecencyDays} days ago"))
                    .ToList()
            });
        }

        // 4. Occasion outreach ---------------------------------------------------------------------
        var occasions = await _db.CustomerOccasions
            .AsNoTracking()
            .Select(o => new { o.CustomerId, o.OccasionType, o.PersonAssociated, o.OccasionDate })
            .ToListAsync();

        DateTime today = now.Date;

        var upcoming = occasions
            .Select(o =>
            {
                DateTime next = NextOccurrence(o.OccasionDate, today);
                return new { Row = o, Next = next, Days = (next - today).Days };
            })
            .Where(x => x.Days <= 14)
            .OrderBy(x => x.Days)
            .ToList();

        if (upcoming.Count > 0)
        {
            var statById = stats.ToDictionary(s => s.CustomerId);
            int bought = upcoming.Count(u => statById.ContainsKey(u.Row.CustomerId));
            decimal fallbackAov = orders > 0 ? revenue / orders : 0m;

            decimal stake = upcoming.Sum(u =>
                statById.TryGetValue(u.Row.CustomerId, out var st) ? st.AvgOrder : fallbackAov);

            actions.Add(new RetentionActionDto
            {
                Key = "occasions",
                Title = "Send occasion greetings before the date",
                Priority = upcoming.Any(u => u.Days <= 7) ? "High" : "Medium",
                Basis =
                    $"{upcoming.Count} birthdays and anniversaries fall in the next 14 days " +
                    $"({bought} of these customers have bought before, average order {Peso(fallbackAov)}). " +
                    "People plan flowers around occasions, so a reminder now reaches them just before they decide.",
                Recommendation =
                    "Send a greeting 5-7 days before the date with an arrangement suggestion based on the customer's saved preferences.",
                SuggestedMessage =
                    "Hi {FirstName}, a special day is coming up! {ShopName} can prepare a fresh arrangement for you - " +
                    "order 3 days ahead and we will deliver it on the day.",
                RevenueAtStake = stake,
                TargetCount = upcoming.Count,
                Customers = upcoming.Take(40).Select(u =>
                {
                    statById.TryGetValue(u.Row.CustomerId, out var st);

                    return new ActionCustomerDto
                    {
                        CustomerId = u.Row.CustomerId,
                        Name = nameOf.TryGetValue(u.Row.CustomerId, out var n) ? n : "Customer",
                        Contact = contactOf.TryGetValue(u.Row.CustomerId, out var c) ? c : string.Empty,
                        DaysSinceLastPurchase = st?.RecencyDays,
                        Purchases = st?.Frequency ?? 0,
                        TotalSpent = st?.Monetary ?? 0m,
                        Note = $"{u.Row.OccasionType} on {u.Next:MMM d} " +
                               (u.Days == 0 ? "(today)" : $"(in {u.Days} days)")
                    };
                }).ToList()
            });
        }

        // 5. Payment follow-up -----------------------------------------------------------------------
        var unpaid = customers.Where(c => c.OutstandingBalance > 0m).ToList();

        if (unpaid.Count > 0)
        {
            var oldestUnpaid = sales
                .Where(s => s.Remaining > 0m)
                .GroupBy(s => s.CustomerId)
                .ToDictionary(g => g.Key, g => g.Min(x => x.Date));

            int overdue = unpaid.Count(u =>
                oldestUnpaid.TryGetValue(u.CustomerId, out var d) && d <= now.AddDays(-14));

            decimal totalUnpaid = unpaid.Sum(u => u.OutstandingBalance);
            var statById = stats.ToDictionary(s => s.CustomerId);

            actions.Add(new RetentionActionDto
            {
                Key = "payment-followup",
                Title = "Follow up unpaid balances",
                Priority = overdue > 0 ? "High" : "Medium",
                Basis =
                    $"{Peso(totalUnpaid)} is still unpaid across {unpaid.Count} customers, and {overdue} of them " +
                    "have owed money for more than 14 days. Unpaid balances tie up cash and can spoil the customer relationship if left too long.",
                Recommendation =
                    "Send a friendly reminder with easy payment options (GCash, PayMaya or cash) and agree on a payment date. " +
                    "Avoid selling on credit again until the balance is settled.",
                SuggestedMessage =
                    "Hi {FirstName}, a friendly reminder from {ShopName} about your remaining balance. " +
                    "You can pay by GCash, PayMaya or cash. Thank you!",
                RevenueAtStake = totalUnpaid,
                TargetCount = unpaid.Count,
                Customers = unpaid.OrderByDescending(u => u.OutstandingBalance).Take(40).Select(u =>
                {
                    statById.TryGetValue(u.CustomerId, out var st);
                    bool hasDate = oldestUnpaid.TryGetValue(u.CustomerId, out var since);

                    return new ActionCustomerDto
                    {
                        CustomerId = u.CustomerId,
                        Name = nameOf[u.CustomerId],
                        Contact = u.ContactNumber ?? string.Empty,
                        DaysSinceLastPurchase = st?.RecencyDays,
                        Purchases = st?.Frequency ?? 0,
                        TotalSpent = st?.Monetary ?? 0m,
                        Note = hasDate
                            ? $"Owes {Peso(u.OutstandingBalance)} since {since:MMM d}"
                            : $"Owes {Peso(u.OutstandingBalance)}"
                    };
                }).ToList()
            });
        }

        // 6. Lost customers ------------------------------------------------------------------------------
        var lost = stats.Where(s => SegmentOf(s) == Lost).OrderByDescending(s => s.Monetary).ToList();

        if (lost.Count > 0)
        {
            actions.Add(new RetentionActionDto
            {
                Key = "reactivate-lost",
                Title = "Try one last message to lost customers",
                Priority = "Low",
                Basis =
                    $"{lost.Count} customers have not bought for more than 6 months (average lifetime spend " +
                    $"{Peso(lost.Average(s => s.Monetary))}). Winning them back costs more than keeping active customers, " +
                    "so use a single low-cost message.",
                Recommendation =
                    "Send one \"we miss you\" message with a limited-time offer. If there is no reply, stop including them in active campaigns.",
                SuggestedMessage =
                    "Hi {FirstName}, we miss you at {ShopName}! Here is a special 15% off voucher valid for 2 weeks.",
                RevenueAtStake = lost.Sum(s => s.AvgOrder),
                TargetCount = lost.Count,
                Customers = lost.Take(40)
                    .Select(s => Row(s, $"Last order {s.RecencyDays} days ago, spent {Peso(s.Monetary)} in total"))
                    .ToList()
            });
        }

        actions = actions
            .OrderBy(a => a.Priority == "High" ? 0 : a.Priority == "Medium" ? 1 : 2)
            .ThenByDescending(a => a.RevenueAtStake)
            .ToList();

        // Sign the suggested messages with this shop's name; {FirstName} stays for each customer.
        string shopName = await ShopName.OfAsync(_db, _tenant.TenantId);

        foreach (var action in actions)
            action.SuggestedMessage = MessageTemplate.Fill(action.SuggestedMessage, shopName: shopName);

        // ---------------------------------------------------------
        // result
        // ---------------------------------------------------------

        var result = new BiSummaryDto
        {
            PeriodLabel = $"{windowStart:MMM yyyy} - {now:MMM yyyy}",
            TotalTransactions = sales.Count,
            TotalRevenue = revenue,
            Orders = orders,
            AverageOrderValue = orders > 0 ? revenue / orders : 0m,
            TotalCustomers = customers.Count,
            BuyingCustomers = stats.Count,
            ActiveCustomers90Days = stats.Count(s => s.RecencyDays <= 90),
            AtRiskCustomers = atRisk.Count,
            RepeatRatePercent = repeatRate,
            Retention90DayPercent = retention,
            RevenueChangePercent = prev30 > 0 ? (double)((rev30 - prev30) / prev30) * 100.0 : 0,
            Monthly = monthly,
            Segments = segments,
            TopProducts = topProducts,
            PaymentMix = paymentMix,
            Actions = actions
        };

        return Ok(result);
    }

    // =============================================================
    // helpers
    // =============================================================


    private static string NormalizeMethod(string? method)
    {
        string m = (method ?? string.Empty).Trim();

        if (m.Length == 0) return "Cash";
        if (m.Equals("Maya", StringComparison.OrdinalIgnoreCase)) return "PayMaya";

        return m;
    }

    private static string Peso(decimal value) =>
        "\u20B1" + value.ToString("N2", CultureInfo.InvariantCulture);

    private static DateTime NextOccurrence(DateTime date, DateTime today)
    {
        int day = Math.Min(date.Day, DateTime.DaysInMonth(today.Year, date.Month));
        var next = new DateTime(today.Year, date.Month, day);

        if (next < today)
        {
            int year = today.Year + 1;
            day = Math.Min(date.Day, DateTime.DaysInMonth(year, date.Month));
            next = new DateTime(year, date.Month, day);
        }

        return next;
    }
}
