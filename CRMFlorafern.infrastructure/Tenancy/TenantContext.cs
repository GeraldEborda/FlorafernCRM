using CRMFlorafern.domain.Enums;

namespace CRMFlorafern.infrastructure.Tenancy;

public class TenantContext : ITenantContext
{
    public int? TenantId { get; private set; }
    public SubscriptionTier? Tier { get; private set; }
    public int? BranchId { get; private set; }
    public bool IsBranchRestricted { get; private set; }
    public bool IsSuperAdmin { get; private set; }

    public void SetTenant(int tenantId, SubscriptionTier tier, int? branchId, bool isBranchRestricted = false)
    {
        TenantId = tenantId;
        Tier = tier;
        BranchId = branchId;
        IsBranchRestricted = isBranchRestricted;
        IsSuperAdmin = false;
    }

    public void SetSuperAdmin()
    {
        Clear();
        IsSuperAdmin = true;
    }

    public void Clear()
    {
        TenantId = null;
        Tier = null;
        BranchId = null;
        IsBranchRestricted = false;
        IsSuperAdmin = false;
    }
}
