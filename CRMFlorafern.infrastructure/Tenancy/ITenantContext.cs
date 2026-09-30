using CRMFlorafern.domain.Enums;

namespace CRMFlorafern.infrastructure.Tenancy;

/// <summary>
/// Who the current request (or seeding run) is acting for. Registered as a scoped service,
/// filled in by SessionAuthAttribute after sign-in and by the seeders while they work on a shop.
///
/// TenantDbContext reads it to:
///   - show only the current shop's rows (global query filter on every ITenantOwned entity);
///   - stamp TenantId (and BranchId on sales and payments) on rows being added.
/// </summary>
public interface ITenantContext
{
    /// <summary>The current shop. Null when signed out or for the SuperAdmin - then shop queries return nothing.</summary>
    int? TenantId { get; }

    SubscriptionTier? Tier { get; }

    /// <summary>The branch new sales and payments are recorded under.</summary>
    int? BranchId { get; }

    /// <summary>True when the user is assigned to one branch and may only see that branch's data.</summary>
    bool IsBranchRestricted { get; }

    bool IsSuperAdmin { get; }

    void SetTenant(int tenantId, SubscriptionTier tier, int? branchId, bool isBranchRestricted = false);

    void SetSuperAdmin();

    void Clear();
}
