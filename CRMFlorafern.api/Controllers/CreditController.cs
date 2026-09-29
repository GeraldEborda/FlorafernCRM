using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CRMFlorafern.api.Auditing;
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
/// Credit &amp; Balances. Florists can view; only Owner and Manager can Pay or Settle
/// (enforced again per-action below, on top of the class-level attribute).
/// </summary>
[ApiController]
[Route("api/credit")]
[SessionAuth(UserRole.Owner, UserRole.Manager, UserRole.Florist)]
public class CreditController : ControllerBase
{
    private const int OverdueAfterDays = 14;

    private readonly CrmDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly AuditLogger _audit;

    public CreditController(CrmDbContext db, ITenantContext tenant, AuditLogger audit)
    {
        _db = db;
        _tenant = tenant;
        _audit = audit;
    }

    // =============================================================
    // GET: api/credit/summary
    // =============================================================

    [HttpGet("summary")]
    public async Task<ActionResult<CreditSummaryDto>> GetSummary()
    {
        // Inactive customers who still owe money are included (flagged IsActive = false), so the total
        // matches the Dashboard and their balance can still be collected.
        var customers = await _db.Customers
            .AsNoTracking()
            .Where(c => c.IsActive || c.OutstandingBalance > 0m)
            .Select(c => new { c.CustomerId, c.FirstName, c.LastName, c.ContactNumber, c.OutstandingBalance, c.IsActive })
            .ToListAsync();

        var salesAgg = await _db.SalesTransactions.NotVoided()
            .AsNoTracking()
            .GroupBy(s => s.CustomerId)
            .Select(g => new
            {
                CustomerId = g.Key,
                Total = g.Sum(s => s.TotalAmount),
                Paid = g.Sum(s => s.AmountPaid)
            })
            .ToListAsync();

        var oldestUnpaid = await _db.SalesTransactions.NotVoided()
            .AsNoTracking()
            .Where(s => s.RemainingBalance > 0m)
            .GroupBy(s => s.CustomerId)
            .Select(g => new { CustomerId = g.Key, Oldest = g.Min(s => s.TransactionDate) })
            .ToListAsync();

        DateTime nowUtc = DateTime.UtcNow;

        var accounts = customers
            .Where(c => c.OutstandingBalance > 0m)
            .Select(c =>
            {
                var agg = salesAgg.FirstOrDefault(a => a.CustomerId == c.CustomerId);
                var since = oldestUnpaid.FirstOrDefault(o => o.CustomerId == c.CustomerId);
                bool overdue = since != null && (nowUtc - since.Oldest).TotalDays > OverdueAfterDays;

                return new CreditAccountDto
                {
                    CustomerId = c.CustomerId,
                    CustomerName = $"{c.FirstName} {c.LastName}".Trim(),
                    IsActive = c.IsActive,
                    ContactNumber = c.ContactNumber ?? string.Empty,
                    TotalPurchased = agg?.Total ?? 0m,
                    TotalPaid = agg?.Paid ?? 0m,
                    Balance = c.OutstandingBalance,
                    OldestUnpaidDate = since?.Oldest,
                    Status = overdue ? "overdue" : "current"
                };
            })
            .OrderByDescending(a => a.Balance)
            .ToList();

        return Ok(new CreditSummaryDto
        {
            TotalOutstanding = accounts.Sum(a => a.Balance),
            TotalCollected = salesAgg.Sum(a => a.Paid),
            OverdueAccounts = accounts.Count(a => a.Status == "overdue"),
            CustomersWithBalance = accounts.Count,
            Accounts = accounts
        });
    }

    // =============================================================
    // GET: api/credit/{customerId}/history
    // =============================================================

    [HttpGet("{customerId:int}/history")]
    public async Task<ActionResult<CreditHistoryDto>> GetHistory(int customerId)
    {
        var customer = await _db.Customers
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.CustomerId == customerId);

        if (customer == null)
            return NotFound(new { message = "Customer not found." });

        var payments = await _db.CreditPayments
            .AsNoTracking()
            .Where(p => p.CustomerId == customerId)
            .OrderByDescending(p => p.CreatedAt)
            .Select(p => new CreditHistoryItemDto
            {
                Kind = p.Kind,
                Amount = p.Amount,
                BalanceAfter = p.BalanceAfter,
                Note = p.Note,
                Date = p.CreatedAt
            })
            .ToListAsync();

        var since = await _db.SalesTransactions.NotVoided()
            .AsNoTracking()
            .Where(s => s.CustomerId == customerId && s.RemainingBalance > 0m)
            .MinAsync(s => (DateTime?)s.TransactionDate);

        bool overdue = since.HasValue && (DateTime.UtcNow - since.Value).TotalDays > OverdueAfterDays;

        return Ok(new CreditHistoryDto
        {
            CustomerId = customerId,
            CustomerName = $"{customer.FirstName} {customer.LastName}".Trim(),
            CurrentBalance = customer.OutstandingBalance,
            Status = customer.OutstandingBalance > 0m ? (overdue ? "overdue" : "current") : "current",
            Items = payments
        });
    }

    // =============================================================
    // POST: api/credit/{customerId}/pay   (partial or full payment)
    // =============================================================

    [HttpPost("{customerId:int}/pay")]
    [SessionAuth(UserRole.Owner, UserRole.Manager)]
    public Task<ActionResult<CreditHistoryItemDto>> Pay(int customerId, [FromBody] RecordPaymentRequest request) =>
        Concurrency.RetryOnceAsync(_db, () => PayCoreAsync(customerId, request));

    private async Task<ActionResult<CreditHistoryItemDto>> PayCoreAsync(int customerId, RecordPaymentRequest request)
    {
        if (request == null || request.Amount <= 0m)
            return BadRequest(new { message = "Please enter an amount greater than zero." });

        var customer = await _db.Customers.FirstOrDefaultAsync(c => c.CustomerId == customerId);

        if (customer == null)
            return NotFound(new { message = "Customer not found." });

        if (customer.OutstandingBalance <= 0m)
            return BadRequest(new { message = "This customer has no outstanding balance." });

        if (request.Amount > customer.OutstandingBalance)
            return BadRequest(new { message = "The amount cannot be more than the outstanding balance." });

        string? note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note!.Trim();
        if (note != null && note.Length > 300)
            return BadRequest(new { message = "The note must be 300 characters or fewer." });

        var (branch, branchError) = await ResolveBranchAsync(request.BranchId);
        if (branchError != null)
            return BadRequest(new { message = branchError });

        decimal before = customer.OutstandingBalance;
        customer.OutstandingBalance -= request.Amount;

        var payment = new CreditPayment
        {
            CustomerId = customerId,
            BranchId = branch!.BranchId,
            Kind = "Payment",
            Amount = request.Amount,
            BalanceBefore = before,
            BalanceAfter = customer.OutstandingBalance,
            Note = note,
            CreatedAt = DateTime.UtcNow,
            RecordedByUserId = CurrentUserId()
        };

        _db.CreditPayments.Add(payment);

        await ApplyToOldestSalesAsync(customerId, request.Amount);
        await _db.SaveChangesAsync();

        await _audit.LogAsync(AuditActions.BalancePayment,
            $"{NameOf(customer)} paid ₱{request.Amount:N2} (balance ₱{before:N2} → ₱{customer.OutstandingBalance:N2}).{NoteText(note)}",
            "Customer", customerId);

        return Ok(ToDto(payment));
    }

    // =============================================================
    // POST: api/credit/{customerId}/settle   (clear the whole balance)
    // =============================================================

    [HttpPost("{customerId:int}/settle")]
    [SessionAuth(UserRole.Owner, UserRole.Manager)]
    public Task<ActionResult<CreditHistoryItemDto>> Settle(int customerId, [FromBody] RecordPaymentRequest? request) =>
        Concurrency.RetryOnceAsync(_db, () => SettleCoreAsync(customerId, request));

    private async Task<ActionResult<CreditHistoryItemDto>> SettleCoreAsync(int customerId, RecordPaymentRequest? request)
    {
        var customer = await _db.Customers.FirstOrDefaultAsync(c => c.CustomerId == customerId);

        if (customer == null)
            return NotFound(new { message = "Customer not found." });

        if (customer.OutstandingBalance <= 0m)
            return BadRequest(new { message = "This customer has no outstanding balance." });

        string? note = string.IsNullOrWhiteSpace(request?.Note) ? null : request!.Note!.Trim();
        if (note != null && note.Length > 300)
            return BadRequest(new { message = "The note must be 300 characters or fewer." });

        var (branch, branchError) = await ResolveBranchAsync(request?.BranchId);
        if (branchError != null)
            return BadRequest(new { message = branchError });

        decimal before = customer.OutstandingBalance;

        var payment = new CreditPayment
        {
            CustomerId = customerId,
            BranchId = branch!.BranchId,
            Kind = "Settle",
            Amount = before,
            BalanceBefore = before,
            BalanceAfter = 0m,
            Note = note,
            CreatedAt = DateTime.UtcNow,
            RecordedByUserId = CurrentUserId()
        };

        customer.OutstandingBalance = 0m;
        _db.CreditPayments.Add(payment);

        await ApplyToOldestSalesAsync(customerId, before);
        await _db.SaveChangesAsync();

        await _audit.LogAsync(AuditActions.BalanceSettled,
            $"Settled {NameOf(customer)}'s balance of ₱{before:N2} (balance → ₱0.00).{NoteText(note)}",
            "Customer", customerId);

        return Ok(ToDto(payment));
    }

    // =============================================================
    // helpers
    // =============================================================

    /// <summary>
    /// Where the payment is recorded, with the same rule as a new sale: staff tied to a branch always use
    /// their own; otherwise the requested branch, or the working branch when none is given. It must exist
    /// in the shop (the tenant filter) and be active.
    /// </summary>
    private async Task<(Branch? Branch, string? Error)> ResolveBranchAsync(int? requestedBranchId)
    {
        int? branchId = _tenant.IsBranchRestricted
            ? _tenant.BranchId
            : requestedBranchId ?? _tenant.BranchId;

        var branch = await _db.Branches.FirstOrDefaultAsync(b => b.BranchId == branchId);

        if (branch == null)
            return (null, "Branch not found.");

        if (!branch.IsActive)
            return (null, $"{branch.Name} is inactive. Choose another branch.");

        return (branch, null);
    }

    /// <summary>
    /// Pays down each unpaid sale (oldest first) so per-sale balances stay correct too.
    /// </summary>
    private async Task ApplyToOldestSalesAsync(int customerId, decimal amount)
    {
        var unpaid = await _db.SalesTransactions.NotVoided()
            .Where(s => s.CustomerId == customerId && s.RemainingBalance > 0m)
            .OrderBy(s => s.TransactionDate)
            .ToListAsync();

        decimal remaining = amount;

        foreach (var sale in unpaid)
        {
            if (remaining <= 0m)
                break;

            decimal apply = Math.Min(remaining, sale.RemainingBalance);

            sale.AmountPaid += apply;
            sale.RemainingBalance -= apply;
            sale.PaymentStatus = sale.RemainingBalance == 0m ? "Fully Paid" : "Partial";

            remaining -= apply;
        }
    }

    private int? CurrentUserId() =>
        HttpContext.Items.TryGetValue(SessionAuthAttribute.UserIdKey, out var uid) && uid is int id ? id : null;

    private static string NameOf(Customer c) => $"{c.FirstName} {c.LastName}".Trim();

    private static string NoteText(string? note) => note == null ? string.Empty : $" Note: {note}";

    private static CreditHistoryItemDto ToDto(CreditPayment p) => new()
    {
        Kind = p.Kind,
        Amount = p.Amount,
        BalanceAfter = p.BalanceAfter,
        Note = p.Note,
        Date = p.CreatedAt
    };
}
