using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace CRMFlorafern.domain.Dtos;

// Place in: CRMFlorafern.domain/Dtos/DashboardDtos.cs

public class DashboardSummaryDto
{
    public int TotalCustomers { get; set; }
    public int ActiveCustomers { get; set; }
    public int NewCustomersThisMonth { get; set; }

    public decimal TodaysSales { get; set; }
    public decimal MonthlySales { get; set; }
    public string MonthLabel { get; set; } = string.Empty;

    public decimal OutstandingBalances { get; set; }
    /// <summary>Loyalty points customers hold right now (the sum of current balances, not points ever issued).</summary>
    public long PointsBalance { get; set; }

    public int UpcomingOccasionsCount { get; set; }

    /// <summary>Customers with fewer than 2 purchases.</summary>
    public int NewCustomerMix { get; set; }

    /// <summary>Customers with 2 or more purchases.</summary>
    public int ReturningCustomerMix { get; set; }

    public List<MonthlySalesDto> SalesByMonth { get; set; } = new();
    public List<UpcomingOccasionItemDto> UpcomingOccasions { get; set; } = new();
    public List<TopCustomerDto> TopCustomers { get; set; } = new();
    public List<RecentTransactionDto> RecentTransactions { get; set; } = new();
}

public class MonthlySalesDto
{
    public string Label { get; set; } = string.Empty;
    public decimal Total { get; set; }
}

public class UpcomingOccasionItemDto
{
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string OccasionType { get; set; } = string.Empty;
    public string? PersonAssociated { get; set; }

    /// <summary>Next time this occasion happens.</summary>
    public DateTime NextDate { get; set; }

    public int DaysAway { get; set; }
}

public class TopCustomerDto
{
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public decimal TotalSpent { get; set; }
}

public class RecentTransactionDto
{
    public int SalesTransactionId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public DateTime TransactionDate { get; set; }
    public decimal TotalAmount { get; set; }
    public string PaymentStatus { get; set; } = string.Empty;

    [JsonIgnore]
    public string Reference => $"TXN-{SalesTransactionId:D6}";
}
