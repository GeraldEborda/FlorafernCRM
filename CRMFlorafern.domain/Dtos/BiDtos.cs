using System;
using System.Collections.Generic;

namespace CRMFlorafern.domain.Dtos;

// Place in: CRMFlorafern.domain/Dtos/BiDtos.cs

public class BiSummaryDto
{
    public string PeriodLabel { get; set; } = string.Empty;

    /// <summary>All sales ever recorded (the exam asks for at least 200).</summary>
    public int TotalTransactions { get; set; }

    // ---- last 12 months ----
    public decimal TotalRevenue { get; set; }
    public int Orders { get; set; }
    public decimal AverageOrderValue { get; set; }

    // ---- customers ----
    public int TotalCustomers { get; set; }
    public int BuyingCustomers { get; set; }
    public int ActiveCustomers90Days { get; set; }
    public int AtRiskCustomers { get; set; }

    /// <summary>Share of buying customers who bought at least twice.</summary>
    public double RepeatRatePercent { get; set; }

    /// <summary>Of the customers who bought 91-180 days ago, the share who bought again in the last 90 days.</summary>
    public double Retention90DayPercent { get; set; }

    /// <summary>Revenue of the last 30 days compared with the 30 days before.</summary>
    public double RevenueChangePercent { get; set; }

    public List<BiMonthDto> Monthly { get; set; } = new();
    public List<BiSegmentDto> Segments { get; set; } = new();
    public List<BiProductDto> TopProducts { get; set; } = new();
    public List<BiPaymentDto> PaymentMix { get; set; } = new();
    public List<RetentionActionDto> Actions { get; set; } = new();
}

public class BiMonthDto
{
    public string Label { get; set; } = string.Empty;
    public decimal Revenue { get; set; }
    public int Orders { get; set; }
}

public class BiSegmentDto
{
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int Customers { get; set; }
    public decimal Revenue { get; set; }
    public double CustomerSharePercent { get; set; }
    public double RevenueSharePercent { get; set; }
}

public class BiProductDto
{
    public string Name { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal Revenue { get; set; }
}

public class BiPaymentDto
{
    public string Method { get; set; } = string.Empty;
    public int Count { get; set; }
    public decimal Amount { get; set; }
    public double SharePercent { get; set; }
}

/// <summary>One recommended customer-retention action and the data it is based on.</summary>
public class RetentionActionDto
{
    public string Key { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;

    /// <summary>High, Medium or Low.</summary>
    public string Priority { get; set; } = "Medium";

    /// <summary>The numbers from the analytics that justify this action.</summary>
    public string Basis { get; set; } = string.Empty;

    public string Recommendation { get; set; } = string.Empty;
    public string SuggestedMessage { get; set; } = string.Empty;
    public decimal RevenueAtStake { get; set; }
    public int TargetCount { get; set; }
    public List<ActionCustomerDto> Customers { get; set; } = new();
}

public class ActionCustomerDto
{
    public int CustomerId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Contact { get; set; } = string.Empty;
    public int? DaysSinceLastPurchase { get; set; }
    public int Purchases { get; set; }
    public decimal TotalSpent { get; set; }
    public string Note { get; set; } = string.Empty;
}
