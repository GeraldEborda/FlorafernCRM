using System;
using System.Collections.Generic;

namespace CRMFlorafern.domain.Dtos;


public class CreditSummaryDto
{
    public decimal TotalOutstanding { get; set; }
    public decimal TotalCollected { get; set; }
    public int OverdueAccounts { get; set; }
    public int CustomersWithBalance { get; set; }
    public List<CreditAccountDto> Accounts { get; set; } = new();
}

public class CreditAccountDto
{
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;

    /// <summary>False for a deactivated customer who still owes money (still listed so it can be collected).</summary>
    public bool IsActive { get; set; } = true;

    public string ContactNumber { get; set; } = string.Empty;

    /// <summary>Total ever purchased (all sales), for context.</summary>
    public decimal TotalPurchased { get; set; }

    /// <summary>Total ever paid.</summary>
    public decimal TotalPaid { get; set; }

    public decimal Balance { get; set; }

    public DateTime? OldestUnpaidDate { get; set; }

    /// <summary>"current" or "overdue" (unpaid for more than 14 days).</summary>
    public string Status { get; set; } = "current";
}

public class CreditHistoryDto
{
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public decimal CurrentBalance { get; set; }
    public string Status { get; set; } = "current";
    public List<CreditHistoryItemDto> Items { get; set; } = new();
}

public class CreditHistoryItemDto
{
    public string Kind { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public decimal BalanceAfter { get; set; }
    public string? Note { get; set; }
    public DateTime Date { get; set; }
}

public class RecordPaymentRequest
{
    public decimal Amount { get; set; }
    public string? Note { get; set; }

    /// <summary>Branch that received the money (the header's branch picker); null = the user's working branch.</summary>
    public int? BranchId { get; set; }
}
