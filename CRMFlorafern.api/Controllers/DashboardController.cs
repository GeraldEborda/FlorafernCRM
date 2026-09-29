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
/// Numbers for the Dashboard screen (same for Owner, Manager and Florist).
/// Place in: CRMFlorafern.api/Controllers/DashboardController.cs
/// </summary>
[ApiController]
[Route("api/dashboard")]
[SessionAuth(UserRole.Owner, UserRole.Manager, UserRole.Florist)]
public class DashboardController : ControllerBase
{
    private readonly CrmDbContext _db;
    private readonly ITenantContext _tenant;

    public DashboardController(CrmDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    /// <summary>Customer numbers are shop-wide; sales numbers follow branchId (staff assigned to a branch: their branch).</summary>
    [HttpGet("summary")]
    public async Task<ActionResult<DashboardSummaryDto>> GetSummary([FromQuery] int? branchId)
    {
        var sales = _db.SalesTransactions.NotVoided().InBranch(BranchScope.Resolve(_tenant, branchId));

        DateTime now = DateTime.Now;
        DateTime today = now.Date;
        DateTime monthStart = new(now.Year, now.Month, 1);
        DateTime firstMonth = monthStart.AddMonths(-5);

        // Dates are stored in UTC, so convert the local boundaries once.
        DateTime sinceUtc = firstMonth.ToUniversalTime();
        DateTime monthStartUtc = monthStart.ToUniversalTime();

        // ---------------- customers ----------------

        int totalCustomers = await _db.Customers.CountAsync();
        int activeCustomers = await _db.Customers.CountAsync(c => c.IsActive);
        int newThisMonth = await _db.Customers.CountAsync(c => c.CreatedAt >= monthStartUtc);

        decimal outstanding = await _db.Customers
            .SumAsync(c => (decimal?)c.OutstandingBalance) ?? 0m;

        // Points customers hold right now (not points ever issued: redemptions lower it).
        long pointsBalance = await _db.Customers
            .SumAsync(c => (long?)c.LoyaltyPoints) ?? 0L;

        // ---------------- sales (last 6 months) ----------------

        var rows = await sales
            .AsNoTracking()
            .Where(s => s.TransactionDate >= sinceUtc)
            .Select(s => new { s.TransactionDate, s.TotalAmount })
            .ToListAsync();

        var local = rows
            .Select(r => new { Date = ToLocal(r.TransactionDate), r.TotalAmount })
            .ToList();

        decimal todaysSales = local
            .Where(r => r.Date.Date == today)
            .Sum(r => r.TotalAmount);

        decimal monthlySales = local
            .Where(r => r.Date >= monthStart)
            .Sum(r => r.TotalAmount);

        var byMonth = new List<MonthlySalesDto>();

        for (int i = 0; i < 6; i++)
        {
            DateTime month = firstMonth.AddMonths(i);

            byMonth.Add(new MonthlySalesDto
            {
                Label = month.ToString("MMM", CultureInfo.InvariantCulture),
                Total = local
                    .Where(r => r.Date.Year == month.Year && r.Date.Month == month.Month)
                    .Sum(r => r.TotalAmount)
            });
        }

        // ---------------- customer mix ----------------

        var purchaseCounts = await sales
            .AsNoTracking()
            .GroupBy(s => s.CustomerId)
            .Select(g => new { CustomerId = g.Key, Count = g.Count() })
            .ToListAsync();

        int returning = purchaseCounts.Count(x => x.Count >= 2);
        int newMix = Math.Max(0, totalCustomers - returning);

        // ---------------- top customers + recent transactions ----------------

        var topRows = await sales
            .AsNoTracking()
            .GroupBy(s => s.CustomerId)
            .Select(g => new { CustomerId = g.Key, Total = g.Sum(s => s.TotalAmount) })
            .OrderByDescending(x => x.Total)
            .Take(5)
            .ToListAsync();

        var recentRows = await sales
            .AsNoTracking()
            .OrderByDescending(s => s.TransactionDate)
            .ThenByDescending(s => s.SalesTransactionId)
            .Take(6)
            .Select(s => new
            {
                s.SalesTransactionId,
                s.CustomerId,
                s.TransactionDate,
                s.TotalAmount,
                s.PaymentStatus
            })
            .ToListAsync();

        // ---------------- occasions ----------------

        // Active customers only, like the Occasions screen.
        var occasionRows = await _db.CustomerOccasions
            .AsNoTracking()
            .Where(o => o.Customer != null && o.Customer.IsActive)
            .Select(o => new { o.CustomerId, o.OccasionType, o.PersonAssociated, o.OccasionDate })
            .ToListAsync();

        var upcomingAll = occasionRows
            .Select(o =>
            {
                DateTime next = NextOccurrence(o.OccasionDate, today);
                return new { Row = o, Next = next, Days = (next - today).Days };
            })
            .Where(x => x.Days <= 90)
            .OrderBy(x => x.Days)
            .ToList();

        var upcomingTop = upcomingAll.Take(5).ToList();

        // ---------------- names for every customer id we need ----------------

        var ids = topRows.Select(x => x.CustomerId)
            .Concat(recentRows.Select(x => x.CustomerId))
            .Concat(upcomingTop.Select(x => x.Row.CustomerId))
            .Distinct()
            .ToList();

        var names = await _db.Customers
            .AsNoTracking()
            .Where(c => ids.Contains(c.CustomerId))
            .Select(c => new { c.CustomerId, c.FirstName, c.LastName })
            .ToListAsync();

        string NameOf(int customerId)
        {
            var n = names.FirstOrDefault(x => x.CustomerId == customerId);
            return n == null ? "Customer" : $"{n.FirstName} {n.LastName}".Trim();
        }

        // ---------------- result ----------------

        var result = new DashboardSummaryDto
        {
            TotalCustomers = totalCustomers,
            ActiveCustomers = activeCustomers,
            NewCustomersThisMonth = newThisMonth,
            TodaysSales = todaysSales,
            MonthlySales = monthlySales,
            MonthLabel = now.ToString("MMM yyyy", CultureInfo.InvariantCulture),
            OutstandingBalances = outstanding,
            PointsBalance = pointsBalance,
            UpcomingOccasionsCount = upcomingAll.Count,
            NewCustomerMix = newMix,
            ReturningCustomerMix = returning,
            SalesByMonth = byMonth,

            UpcomingOccasions = upcomingTop
                .Select(x => new UpcomingOccasionItemDto
                {
                    CustomerId = x.Row.CustomerId,
                    CustomerName = NameOf(x.Row.CustomerId),
                    OccasionType = x.Row.OccasionType,
                    PersonAssociated = x.Row.PersonAssociated,
                    NextDate = x.Next,
                    DaysAway = x.Days
                })
                .ToList(),

            TopCustomers = topRows
                .Select(x => new TopCustomerDto
                {
                    CustomerId = x.CustomerId,
                    CustomerName = NameOf(x.CustomerId),
                    TotalSpent = x.Total
                })
                .ToList(),

            RecentTransactions = recentRows
                .Select(x => new RecentTransactionDto
                {
                    SalesTransactionId = x.SalesTransactionId,
                    CustomerName = NameOf(x.CustomerId),
                    TransactionDate = x.TransactionDate,
                    TotalAmount = x.TotalAmount,
                    PaymentStatus = x.PaymentStatus
                })
                .ToList()
        };

        return Ok(result);
    }

    private static DateTime ToLocal(DateTime utc) =>
        DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime();

    /// <summary>Next time a yearly occasion (birthday, anniversary) happens, from today on.</summary>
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
