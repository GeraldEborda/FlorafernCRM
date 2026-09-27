using System;

namespace CRMFlorafern.domain.Entities;

/// <summary>
/// A physical store of a shop. Every tenant gets one main branch automatically;
/// only Enterprise tenants can add more (Feature.Branching).
/// </summary>
public class Branch : ITenantOwned
{
    public int BranchId { get; set; }

    public int TenantId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Address { get; set; } = string.Empty;

    public string ContactNumber { get; set; } = string.Empty;

    /// <summary>The branch created with the shop. It cannot be deactivated.</summary>
    public bool IsMain { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Tenant? Tenant { get; set; }
}
