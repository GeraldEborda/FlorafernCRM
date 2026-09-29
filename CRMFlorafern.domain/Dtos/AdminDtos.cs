using System;
using System.Collections.Generic;

using CRMFlorafern.domain.Enums;

namespace CRMFlorafern.domain.Dtos;

// Super Admin module: shops (tenants), subscriptions and cross-tenant BI.
// Only totals per shop are exposed here - never individual customers' details.

/// <summary>One row of the Super Admin's Tenants grid.</summary>
public class TenantListItemDto
{
    public int TenantId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public SubscriptionTier Tier { get; set; }
    public bool IsActive { get; set; }
    public string ContactEmail { get; set; } = string.Empty;
    public string ContactNumber { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public int BranchCount { get; set; }
    public int UserCount { get; set; }
    public int CustomerCount { get; set; }
    public decimal TotalSales { get; set; }
    public DateTime? SubscriptionEndDate { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>Creates a shop together with its main branch, first subscription and Owner account.</summary>
public class CreateTenantRequest
{
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public SubscriptionTier Tier { get; set; } = SubscriptionTier.Micro;
    public string ContactEmail { get; set; } = string.Empty;
    public string ContactNumber { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;

    public decimal MonthlyFee { get; set; }
    public DateTime? SubscriptionEndDate { get; set; }

    public string OwnerFirstName { get; set; } = string.Empty;
    public string OwnerLastName { get; set; } = string.Empty;
    public string OwnerUsername { get; set; } = string.Empty;
    public string OwnerPassword { get; set; } = string.Empty;
}

/// <summary>Who got the new password (the password itself is never sent back).</summary>
public class OwnerPasswordResetDto
{
    public string OwnerName { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
}

public class UpdateTenantRequest
{
    public string Name { get; set; } = string.Empty;
    public string ContactEmail { get; set; } = string.Empty;
    public string ContactNumber { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
}

public class SetTenantStatusRequest
{
    public bool IsActive { get; set; }
}

public class SubscriptionDto
{
    public int SubscriptionId { get; set; }
    public int TenantId { get; set; }
    public string TenantName { get; set; } = string.Empty;
    public SubscriptionTier Tier { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public decimal MonthlyFee { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? Notes { get; set; }
}

/// <summary>A shop owner's own plan (the Owner's read-only "Subscription" screen).</summary>
public class ShopSubscriptionDto
{
    public string TenantName { get; set; } = string.Empty;
    public SubscriptionTier Tier { get; set; }
    public List<string> Features { get; set; } = new();
    public SubscriptionDto? Current { get; set; }
    public List<SubscriptionDto> History { get; set; } = new();
}

/// <summary>Upgrade, downgrade or renew: ends the current subscription and starts a new one.</summary>
public class ChangePlanRequest
{
    public SubscriptionTier Tier { get; set; }
    public decimal MonthlyFee { get; set; }
    public DateTime? EndDate { get; set; }
    public string? Notes { get; set; }
}

/// <summary>Cross-tenant analytics for the Super Admin's Platform BI screen.</summary>
public class PlatformBiDto
{
    public int TotalTenants { get; set; }
    public int ActiveTenants { get; set; }
    public decimal MonthlyRecurringRevenue { get; set; }
    public decimal TotalSalesAllTenants { get; set; }

    public List<TierCountDto> TenantsPerTier { get; set; } = new();
    public List<TenantSalesDto> TopTenants { get; set; } = new();
    public List<MonthlyPlatformPointDto> Monthly { get; set; } = new();
    public List<SubscriptionDto> ExpiringSoon { get; set; } = new();
}

public class TierCountDto
{
    public SubscriptionTier Tier { get; set; }
    public int Count { get; set; }
}

public class TenantSalesDto
{
    public int TenantId { get; set; }
    public string TenantName { get; set; } = string.Empty;
    public SubscriptionTier Tier { get; set; }
    public decimal TotalSales { get; set; }
    public int TransactionCount { get; set; }
}

public class MonthlyPlatformPointDto
{
    /// <summary>First day of the month.</summary>
    public DateTime Month { get; set; }
    public decimal Sales { get; set; }
    public int NewTenants { get; set; }
}
