using System;

using CRMFlorafern.domain.Enums;

namespace CRMFlorafern.domain.Entities;

/// <summary>
/// One subscription period of a shop, managed by the Super Admin. A change of plan or a renewal
/// adds a new row, so the table doubles as the shop's billing history. Tenant.Tier is kept equal
/// to the Tier of the current Active row.
/// </summary>
public class Subscription : ITenantOwned
{
    public int SubscriptionId { get; set; }

    public int TenantId { get; set; }

    public SubscriptionTier Tier { get; set; }

    public DateTime StartDate { get; set; } = DateTime.UtcNow;

    /// <summary>Null = no end date.</summary>
    public DateTime? EndDate { get; set; }

    public decimal MonthlyFee { get; set; }

    /// <summary>Active, Expired, or Cancelled.</summary>
    public string Status { get; set; } = "Active";

    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public int? CreatedByUserId { get; set; }

    public Tenant? Tenant { get; set; }
}
