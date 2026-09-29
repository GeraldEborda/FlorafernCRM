using System.Globalization;
using CRMFlorafern.api.Security;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.domain.Entities;
using CRMFlorafern.domain.Enums;
using CRMFlorafern.infrastructure.data;
using CRMFlorafern.infrastructure.Tenancy;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRMFlorafern.api.Controllers;

/// <summary>
/// Reports for the Owner and Manager. Every report returns the same shape
/// (4 summary tiles + a chart + a table) so the screen can show, export and print all of them.
///
///   GET api/reports/customer-growth?from=2026-01-01&amp;to=2026-09-20
///   customer-growth, top-customers, daily-sales, sales-by-product, payment-methods,
///   points-earned, outstanding-balances, reminder-activity
///
/// Place in: CRMFlorafern.api/Controllers/ReportsController.cs
/// </summary>
[ApiController]
[Route("api/reports")]
[SessionAuth(UserRole.Owner, UserRole.Manager)]
[RequireFeature(Feature.BusinessIntelligence)]   // Small and Enterprise plans
public class ReportsController : ControllerBase
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private readonly CrmDbContext _db;
    private readonly ITenantContext _tenant;

    // Set per request in Get: the branch whose sales the report covers (null = all branches).
    private int? _branchId;

    public ReportsController(CrmDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    /// <summary>The sales every report uses: voided sales never count.</summary>
    private IQueryable<SalesTransaction> Sales() => _db.SalesTransactions.NotVoided().InBranch(_branchId);

    private sealed class SaleRow
    {
        public int Id { get; init; }
        public int CustomerId { get; init; }
        public DateTime Date { get; init; }
        public DateTime Local { get; init; }
        public decimal Total { get; init; }
        public decimal Paid { get; init; }
        public decimal Remaining { get; init; }
        public decimal Discount { get; init; }
        public string Method { get; init; } = string.Empty;
    }

    private sealed class CustRow
    {
        public int CustomerId { get; init; }
        public string Name { get; init; } = string.Empty;
        public string Contact { get; init; } = string.Empty;
        public DateTime CreatedAt { get; init; }
        public int Points { get; init; }
        public decimal Balance { get; init; }
    }

    private sealed class Ctx
    {
        public DateTime From { get; init; }
        public DateTime To { get; init; }
        public DateTime FromUtc { get; init; }
        public DateTime ToUtc { get; init; }
        public List<SaleRow> AllSales { get; init; } = new();
        public List<SaleRow> Sales { get; init; } = new();
        public List<CustRow> Customers { get; init; } = new();
        public Dictionary<int, string> Names { get; init; } = new();
    }

    // =============================================================
    // GET: api/reports/{key}?from=&to=
    // =============================================================

    [HttpGet("{key}")]
    public async Task<ActionResult<ReportResultDto>> Get(
        string key,
        [FromQuery] DateTime from,
        [FromQuery] DateTime to,
        [FromQuery] int? branchId)
    {
        _branchId = BranchScope.Resolve(_tenant, branchId);

        if (from == default || to == default)
            return BadRequest(new { message = "Please choose a start and end date." });

        from = from.Date;
        to = to.Date;

        if (to < from)
            return BadRequest(new { message = "The end date must be on or after the start date." });

        if ((to - from).TotalDays > 366 * 5)
            return BadRequest(new { message = "Please choose a period of 5 years or less." });

        var ctx = await LoadAsync(from, to);

        ReportResultDto report;

        switch (key.ToLowerInvariant())
        {
            case "customer-growth": report = CustomerGrowth(ctx); break;
            case "top-customers": report = TopCustomers(ctx); break;
            case "daily-sales": report = DailySales(ctx); break;
            case "sales-by-product": report = await SalesByProductAsync(ctx); break;
            case "payment-methods": report = PaymentMethods(ctx); break;
            case "points-earned": report = PointsEarned(ctx); break;
            case "outstanding-balances": report = OutstandingBalances(ctx); break;
            case "reminder-activity": report = await ReminderActivityAsync(ctx); break;
            default: return NotFound(new { message = "Unknown report." });
        }

        report.Subtitle = $"{from:MMM d, yyyy} - {to:MMM d, yyyy}";
        report.Stats = Stats(ctx);

        return Ok(report);
    }

    // =============================================================
    // data
    // =============================================================

    private async Task<Ctx> LoadAsync(DateTime from, DateTime to)
    {
        DateTime fromUtc = DateTime.SpecifyKind(from, DateTimeKind.Local).ToUniversalTime();
        DateTime toUtc = DateTime.SpecifyKind(to.AddDays(1), DateTimeKind.Local).ToUniversalTime();

        var saleRows = await Sales()
            .AsNoTracking()
            .Select(s => new
            {
                s.SalesTransactionId,
                s.CustomerId,
                s.TransactionDate,
                s.TotalAmount,
                s.AmountPaid,
                s.RemainingBalance,
                s.Discount,
                s.PaymentMethod
            })
            .ToListAsync();

        var all = saleRows
            .Select(r => new SaleRow
            {
                Id = r.SalesTransactionId,
                CustomerId = r.CustomerId,
                Date = r.TransactionDate,
                Local = ToLocal(r.TransactionDate),
                Total = r.TotalAmount,
                Paid = r.AmountPaid,
                Remaining = r.RemainingBalance,
                Discount = r.Discount,
                Method = NormalizeMethod(r.PaymentMethod)
            })
            .ToList();

        var customerRows = await _db.Customers
            .AsNoTracking()
            .Select(c => new
            {
                c.CustomerId,
                c.FirstName,
                c.LastName,
                c.ContactNumber,
                c.CreatedAt,
                c.LoyaltyPoints,
                c.OutstandingBalance
            })
            .ToListAsync();

        var customers = customerRows
            .Select(c => new CustRow
            {
                CustomerId = c.CustomerId,
                Name = $"{c.FirstName} {c.LastName}".Trim(),
                Contact = c.ContactNumber ?? string.Empty,
                CreatedAt = c.CreatedAt,
                Points = c.LoyaltyPoints,
                Balance = c.OutstandingBalance
            })
            .ToList();

        return new Ctx
        {
            From = from,
            To = to,
            FromUtc = fromUtc,
            ToUtc = toUtc,
            AllSales = all,
            Sales = all.Where(s => s.Date >= fromUtc && s.Date < toUtc).ToList(),
            Customers = customers,
            Names = customers.ToDictionary(c => c.CustomerId, c => c.Name)
        };
    }

    private static List<ReportStatDto> Stats(Ctx c) => new()
    {
        new ReportStatDto { Label = "Total Sales", Value = Money(c.Sales.Sum(s => s.Total)) },
        new ReportStatDto { Label = "Total Customers", Value = Count(c.Customers.Count) },
        new ReportStatDto { Label = "Loyalty Points", Value = Count(c.Customers.Sum(x => x.Points)) },
        new ReportStatDto { Label = "Outstanding", Value = Money(c.Customers.Sum(x => x.Balance)) }
    };

    // =============================================================
    // 1. Customer growth
    // =============================================================

    private static ReportResultDto CustomerGrowth(Ctx c)
    {
        var joined = c.Customers
            .Where(x => x.CreatedAt >= c.FromUtc && x.CreatedAt < c.ToUtc)
            .OrderByDescending(x => x.CreatedAt)
            .ToList();

        var perCustomer = c.AllSales
            .GroupBy(s => s.CustomerId)
            .ToDictionary(g => g.Key, g => new { Count = g.Count(), Total = g.Sum(s => s.Total) });

        var chart = MonthStarts(c.From, c.To)
            .Select(m => new ReportPointDto
            {
                Label = m.ToString("MMM yy", Inv),
                Value = joined.Count(x =>
                {
                    var l = ToLocal(x.CreatedAt);
                    return l.Year == m.Year && l.Month == m.Month;
                })
            })
            .ToList();

        return new ReportResultDto
        {
            Title = "Customer Growth",
            ChartTitle = "New customers per month",
            ChartKind = "bar",
            ChartIsMoney = false,
            ChartPoints = chart,
            Columns = new List<ReportColumnDto>
            {
                Col("Customer"), Col("Contact"), Col("Joined"),
                Col("Purchases", true, true), Col("Total Spent", true, true),
                Col("Points", true, true), Col("Balance", true, true)
            },
            Rows = joined.Select(x =>
            {
                perCustomer.TryGetValue(x.CustomerId, out var agg);

                return new List<string>
                {
                    x.Name,
                    x.Contact,
                    ToLocal(x.CreatedAt).ToString("yyyy-MM-dd", Inv),
                    Count(agg?.Count ?? 0),
                    Money(agg?.Total ?? 0m),
                    Count(x.Points),
                    Money(x.Balance)
                };
            }).ToList(),
            Note = $"{joined.Count} customer(s) joined in this period."
        };
    }

    // =============================================================
    // 2. Top customers
    // =============================================================

    private static ReportResultDto TopCustomers(Ctx c)
    {
        var rows = c.Sales
            .GroupBy(s => s.CustomerId)
            .Select(g => new
            {
                CustomerId = g.Key,
                Count = g.Count(),
                Total = g.Sum(s => s.Total),
                Last = g.Max(s => s.Local)
            })
            .OrderByDescending(x => x.Total)
            .ToList();

        return new ReportResultDto
        {
            Title = "Top Customers",
            ChartTitle = "Top 8 customers by amount spent",
            ChartKind = "bar",
            ChartIsMoney = true,
            ChartPoints = rows.Take(8)
                .Select(x => new ReportPointDto { Label = ShortName(c, x.CustomerId), Value = x.Total })
                .ToList(),
            Columns = new List<ReportColumnDto>
            {
                Col("Rank", true, true), Col("Customer"),
                Col("Purchases", true, true), Col("Total Spent", true, true),
                Col("Average Order", true, true), Col("Last Purchase")
            },
            Rows = rows.Select((x, i) => new List<string>
            {
                (i + 1).ToString(Inv),
                NameOf(c, x.CustomerId),
                Count(x.Count),
                Money(x.Total),
                Money(x.Count > 0 ? x.Total / x.Count : 0m),
                x.Last.ToString("yyyy-MM-dd", Inv)
            }).ToList(),
            Note = "Customers ranked by the total of their sales in this period."
        };
    }

    // =============================================================
    // 3. Daily sales
    // =============================================================

    private static ReportResultDto DailySales(Ctx c)
    {
        var byDay = c.Sales
            .GroupBy(s => s.Local.Date)
            .OrderByDescending(g => g.Key)
            .ToList();

        var chart = new List<ReportPointDto>();
        bool daily = (c.To - c.From).TotalDays <= 62;

        if (daily)
        {
            for (DateTime d = c.From; d <= c.To; d = d.AddDays(1))
            {
                chart.Add(new ReportPointDto
                {
                    Label = d.ToString("MMM d", Inv),
                    Value = c.Sales.Where(s => s.Local.Date == d).Sum(s => s.Total)
                });
            }
        }
        else
        {
            foreach (var m in MonthStarts(c.From, c.To))
            {
                chart.Add(new ReportPointDto
                {
                    Label = m.ToString("MMM yy", Inv),
                    Value = c.Sales.Where(s => s.Local.Year == m.Year && s.Local.Month == m.Month).Sum(s => s.Total)
                });
            }
        }

        return new ReportResultDto
        {
            Title = "Daily Sales",
            ChartTitle = daily ? "Sales per day" : "Sales per month",
            ChartKind = "line",
            ChartIsMoney = true,
            ChartPoints = chart,
            Columns = new List<ReportColumnDto>
            {
                Col("Date"), Col("Transactions", true, true), Col("Sales", true, true),
                Col("Collected", true, true), Col("Outstanding", true, true)
            },
            Rows = byDay.Select(g => new List<string>
            {
                g.Key.ToString("yyyy-MM-dd", Inv),
                Count(g.Count()),
                Money(g.Sum(s => s.Total)),
                Money(g.Sum(s => s.Paid)),
                Money(g.Sum(s => s.Remaining))
            }).ToList(),
            Note = $"{byDay.Count} day(s) with sales. Days without sales are not listed."
        };
    }

    // =============================================================
    // 4. Sales by product
    // =============================================================

    private async Task<ReportResultDto> SalesByProductAsync(Ctx c)
    {
        var lines = await (
            from d in _db.SalesDetails.AsNoTracking()
            join s in Sales().AsNoTracking() on d.SalesTransactionId equals s.SalesTransactionId
            where s.TransactionDate >= c.FromUtc && s.TransactionDate < c.ToUtc
            select new { d.ProductId, d.Quantity, d.Subtotal })
            .ToListAsync();

        var names = (await _db.Products
                .AsNoTracking()
                .Select(p => new { p.ProductId, p.ProductName })
                .ToListAsync())
            .ToDictionary(p => p.ProductId, p => p.ProductName);

        var rows = lines
            .GroupBy(l => l.ProductId)
            .Select(g => new
            {
                Name = names.TryGetValue(g.Key, out var n) ? n : "Product",
                Quantity = g.Sum(x => x.Quantity),
                Revenue = g.Sum(x => x.Subtotal)
            })
            .OrderByDescending(x => x.Revenue)
            .ToList();

        decimal total = rows.Sum(r => r.Revenue);

        return new ReportResultDto
        {
            Title = "Sales by Product",
            ChartTitle = "Top 8 products by revenue",
            ChartKind = "bar",
            ChartIsMoney = true,
            ChartPoints = rows.Take(8).Select(r => new ReportPointDto { Label = r.Name, Value = r.Revenue }).ToList(),
            Columns = new List<ReportColumnDto>
            {
                Col("Product"), Col("Quantity Sold", true, true), Col("Revenue", true, true), Col("Share", true)
            },
            Rows = rows.Select(r => new List<string>
            {
                r.Name,
                Count(r.Quantity),
                Money(r.Revenue),
                (total > 0 ? (double)(r.Revenue / total) * 100 : 0).ToString("0.#", Inv) + "%"
            }).ToList(),
            Note = "Revenue is the total of the item lines, before any points discount."
        };
    }

    // =============================================================
    // 5. Payment methods
    // =============================================================

    private static ReportResultDto PaymentMethods(Ctx c)
    {
        var rows = c.Sales
            .GroupBy(s => s.Method)
            .Select(g => new { Method = g.Key, Count = g.Count(), Amount = g.Sum(s => s.Total) })
            .OrderByDescending(x => x.Amount)
            .ToList();

        decimal total = rows.Sum(r => r.Amount);

        return new ReportResultDto
        {
            Title = "Payment Methods",
            ChartTitle = "Sales amount by payment method",
            ChartKind = "bar",
            ChartIsMoney = true,
            ChartPoints = rows.Select(r => new ReportPointDto { Label = r.Method, Value = r.Amount }).ToList(),
            Columns = new List<ReportColumnDto>
            {
                Col("Payment Method"), Col("Transactions", true, true), Col("Amount", true, true), Col("Share", true)
            },
            Rows = rows.Select(r => new List<string>
            {
                r.Method,
                Count(r.Count),
                Money(r.Amount),
                (total > 0 ? (double)(r.Amount / total) * 100 : 0).ToString("0.#", Inv) + "%"
            }).ToList(),
            Note = "Shows how customers prefer to pay (Cash, GCash, PayMaya or Card)."
        };
    }

    // =============================================================
    // 6. Loyalty points earned & redeemed
    // =============================================================

    private static ReportResultDto PointsEarned(Ctx c)
    {
        var rows = c.Sales
            .GroupBy(s => s.CustomerId)
            .Select(g => new
            {
                CustomerId = g.Key,
                Earned = g.Sum(x => (int)Math.Floor(x.Total / 100m)),
                Redeemed = g.Sum(x => (int)x.Discount)
            })
            .OrderByDescending(x => x.Earned)
            .ToList();

        var balances = c.Customers.ToDictionary(x => x.CustomerId, x => x.Points);

        var chart = MonthStarts(c.From, c.To)
            .Select(m => new ReportPointDto
            {
                Label = m.ToString("MMM yy", Inv),
                Value = c.Sales
                    .Where(s => s.Local.Year == m.Year && s.Local.Month == m.Month)
                    .Sum(s => (int)Math.Floor(s.Total / 100m))
            })
            .ToList();

        return new ReportResultDto
        {
            Title = "Points Earned & Redeemed",
            ChartTitle = "Loyalty points earned per month",
            ChartKind = "line",
            ChartIsMoney = false,
            ChartPoints = chart,
            Columns = new List<ReportColumnDto>
            {
                Col("Customer"), Col("Points Earned", true, true),
                Col("Points Redeemed", true, true), Col("Current Balance", true, true)
            },
            Rows = rows.Select(r => new List<string>
            {
                NameOf(c, r.CustomerId),
                Count(r.Earned),
                Count(r.Redeemed),
                Count(balances.TryGetValue(r.CustomerId, out var b) ? b : 0)
            }).ToList(),
            Note = "Every " + "\u20B1" + "100 spent earns 1 point. Points redeemed are the points discounts used at checkout (1 point = " + "\u20B1" + "1)."
        };
    }

    // =============================================================
    // 7. Outstanding balances
    // =============================================================

    private static ReportResultDto OutstandingBalances(Ctx c)
    {
        DateTime nowUtc = DateTime.UtcNow;

        var oldest = c.AllSales
            .Where(s => s.Remaining > 0m)
            .GroupBy(s => s.CustomerId)
            .ToDictionary(g => g.Key, g => g.Min(s => s.Date));

        var owing = c.Customers
            .Where(x => x.Balance > 0m)
            .OrderByDescending(x => x.Balance)
            .ToList();

        return new ReportResultDto
        {
            Title = "Outstanding Balances",
            ChartTitle = "Top 8 unpaid balances",
            ChartKind = "bar",
            ChartIsMoney = true,
            ChartPoints = owing.Take(8)
                .Select(x => new ReportPointDto { Label = ShortName(c, x.CustomerId), Value = x.Balance })
                .ToList(),
            Columns = new List<ReportColumnDto>
            {
                Col("Customer"), Col("Contact"), Col("Outstanding", true, true),
                Col("Oldest Unpaid Sale"), Col("Days Owed", true, true), Col("Status")
            },
            Rows = owing.Select(x =>
            {
                bool has = oldest.TryGetValue(x.CustomerId, out var since);
                int days = has ? Math.Max(0, (int)(nowUtc - since).TotalDays) : 0;

                return new List<string>
                {
                    x.Name,
                    x.Contact,
                    Money(x.Balance),
                    has ? ToLocal(since).ToString("yyyy-MM-dd", Inv) : "-",
                    has ? Count(days) : "-",
                    days > 14 ? "overdue" : "current"
                };
            }).ToList(),
            Note = "Balances are as of today, so the date range does not change this report. " +
                   "A balance is overdue after 14 days."
        };
    }

    // =============================================================
    // 8. Reminder activity (Marketing Reports)
    // =============================================================

    private async Task<ReportResultDto> ReminderActivityAsync(Ctx c)
    {
        var notes = await _db.Notifications
            .AsNoTracking()
            .Where(n => n.CreatedAt >= c.FromUtc && n.CreatedAt < c.ToUtc)
            .OrderByDescending(n => n.CreatedAt)
            .ToListAsync();

        var chart = notes
            .GroupBy(n => n.Type)
            .Select(g => new ReportPointDto { Label = g.Key, Value = g.Count() })
            .OrderByDescending(p => p.Value)
            .ToList();

        int sent = notes.Count(n => n.Status == "sent");

        return new ReportResultDto
        {
            Title = "Reminder Activity",
            ChartTitle = "Notifications by type",
            ChartKind = "bar",
            ChartIsMoney = false,
            ChartPoints = chart,
            Columns = new List<ReportColumnDto>
            {
                Col("Date"), Col("Type"), Col("Customer"), Col("Status"), Col("Message")
            },
            Rows = notes.Select(n => new List<string>
            {
                ToLocal(n.CreatedAt).ToString("yyyy-MM-dd", Inv),
                n.Type,
                n.CustomerId.HasValue && c.Names.TryGetValue(n.CustomerId.Value, out var name) ? name : "-",
                n.Status,
                n.Message.Length > 90 ? n.Message[..90] + "..." : n.Message
            }).ToList(),
            Note = $"{notes.Count} notification(s) in this period: {sent} sent, {notes.Count - sent} pending."
        };
    }

    // =============================================================
    // helpers
    // =============================================================

    private static ReportColumnDto Col(string header, bool right = false, bool numeric = false) =>
        new() { Header = header, RightAligned = right, Numeric = numeric };

    private static DateTime ToLocal(DateTime utc) =>
        DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime();

    private static string NormalizeMethod(string? method)
    {
        string m = (method ?? string.Empty).Trim();

        if (m.Length == 0) return "Cash";
        if (m.Equals("Maya", StringComparison.OrdinalIgnoreCase)) return "PayMaya";

        return m;
    }

    private static string Money(decimal value) =>
        "\u20B1" + value.ToString("N2", Inv);

    private static string Count(int value) => value.ToString("N0", Inv);

    private static string NameOf(Ctx c, int customerId) =>
        c.Names.TryGetValue(customerId, out var n) ? n : "Customer";

    private static string ShortName(Ctx c, int customerId)
    {
        string full = NameOf(c, customerId);
        var parts = full.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        return parts.Length > 1 ? $"{parts[0]} {parts[^1][0]}." : full;
    }
        
    private static List<DateTime> MonthStarts(DateTime from, DateTime to)
    {
        var list = new List<DateTime>();
        var month = new DateTime(from.Year, from.Month, 1);

        while (month <= to)
        {
            list.Add(month);
            month = month.AddMonths(1);
        }

        return list;
    }
}
