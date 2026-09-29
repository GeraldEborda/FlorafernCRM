using CRMFlorafern.domain.Enums;
using CRMFlorafern.domain.Tenancy;
using CRMFlorafern.infrastructure.data;
using CRMFlorafern.infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace CRMFlorafern.api.Security;

/// <summary>
/// Everything sign-in and SessionAuth need to know about a user and their shop, loaded in one query.
/// Used by AuthController (login, me) and SessionAuthAttribute so both apply the same rules.
/// </summary>
public sealed record ShopAccess(
    int UserId,
    UserRole Role,
    bool UserIsActive,
    int? TenantId,
    string? TenantName,
    SubscriptionTier? Tier,
    bool TenantIsActive,
    bool HasActiveSubscription,
    int? AssignedBranchId,
    string? BranchName,
    int? MainBranchId,
    string? MainBranchName,
    bool TermsAgreed)
{
    public bool IsSuperAdmin => Role == UserRole.SuperAdmin;

    /// <summary>
    /// Tied to one branch: only while the plan includes branches. After a downgrade from Enterprise,
    /// staff who were assigned to a branch work shop-wide again (the shop only uses its main branch).
    /// </summary>
    public bool IsBranchRestricted =>
        AssignedBranchId != null && Tier is SubscriptionTier t && TierFeatures.Has(t, Feature.Branching);

    /// <summary>The branch new sales and payments go to: the user's own branch, otherwise the shop's main branch.</summary>
    public int? WorkingBranchId => IsBranchRestricted ? AssignedBranchId : MainBranchId;

    /// <summary>Name of WorkingBranchId.</summary>
    public string? WorkingBranchName => IsBranchRestricted ? BranchName : MainBranchName;

    /// <summary>Null when the user may use the app; otherwise the reason they may not.</summary>
    public string? DenialReason =>
        !UserIsActive ? "Your account is not active. Please contact your shop owner."
        : IsSuperAdmin ? null
        : TenantId is null ? "Your account is not assigned to a shop. Please contact Florafern."
        : !TenantIsActive ? "Your shop's account has been deactivated. Please contact Florafern."
        : !HasActiveSubscription ? "Your shop has no active subscription (it has expired or was cancelled). Please contact Florafern to renew."
        : null;

    /// <summary>Points ITenantContext (and so every CrmDbContext query) at this user's shop and branch.</summary>
    public void ApplyTo(ITenantContext tenantContext)
    {
        if (IsSuperAdmin || TenantId is null || Tier is null)
        {
            if (IsSuperAdmin) tenantContext.SetSuperAdmin();
            else tenantContext.Clear();
            return;
        }

        tenantContext.SetTenant(TenantId.Value, Tier.Value, WorkingBranchId, IsBranchRestricted);
    }

    public static Task<ShopAccess?> LoadAsync(CrmDbContext db, int userId)
    {
        DateTime now = DateTime.UtcNow;

        // IgnoreQueryFilters: this runs before the shop is known, so the tenant filters would hide everything.
        return db.Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(u => u.UserId == userId)
            .Select(u => new ShopAccess(
                u.UserId,
                u.Role,
                u.IsActive,
                u.TenantId,
                u.Tenant != null ? u.Tenant.Name : null,
                u.Tenant != null ? u.Tenant.Tier : null,
                u.Tenant != null && u.Tenant.IsActive,
                u.Tenant != null && u.Tenant.Subscriptions.Any(s =>
                    s.Status == "Active" && (s.EndDate == null || s.EndDate >= now)),
                u.BranchId,
                u.Branch != null ? u.Branch.Name : null,
                u.Tenant != null
                    ? u.Tenant.Branches.Where(b => b.IsMain).Select(b => (int?)b.BranchId).FirstOrDefault()
                    : null,
                u.Tenant != null
                    ? u.Tenant.Branches.Where(b => b.IsMain).Select(b => b.Name).FirstOrDefault()
                    : null,
                u.TermsAgreedAt != null && u.TermsVersion == TermsOfUse.CurrentVersion))
            .FirstOrDefaultAsync();
    }
}
