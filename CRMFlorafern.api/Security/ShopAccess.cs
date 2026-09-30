using CRMFlorafern.domain.Enums;
using CRMFlorafern.domain.Tenancy;
using CRMFlorafern.infrastructure.data;
using CRMFlorafern.infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace CRMFlorafern.api.Security;

/// <summary>
/// Everything sign-in and SessionAuth need to know about a user and their shop: the account, shop and
/// subscription from the master database, and the branch names from the shop's own database.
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
    bool HasDatabase,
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
        : !HasDatabase ? "Your shop's database has not been set up yet. Please contact Florafern."
        : null;

    /// <summary>Points ITenantContext (and so the request's TenantDbContext) at this user's shop and branch.</summary>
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

    public static async Task<ShopAccess?> LoadAsync(MasterDbContext master, ITenantDbFactory shops, int userId)
    {
        DateTime now = DateTime.UtcNow;

        var u = await master.Users
            .AsNoTracking()
            .Where(x => x.UserId == userId)
            .Select(x => new
            {
                x.UserId,
                x.Role,
                x.IsActive,
                x.TenantId,
                TenantName = x.Tenant != null ? x.Tenant.Name : null,
                Tier = x.Tenant != null ? (SubscriptionTier?)x.Tenant.Tier : null,
                TenantIsActive = x.Tenant != null && x.Tenant.IsActive,
                HasActiveSubscription = x.Tenant != null && x.Tenant.Subscriptions.Any(s =>
                    s.Status == "Active" && (s.EndDate == null || s.EndDate >= now)),
                HasDatabase = x.Tenant != null && x.Tenant.Database != null,
                x.BranchId,
                TermsAgreed = x.TermsAgreedAt != null && x.TermsVersion == TermsOfUse.CurrentVersion
            })
            .FirstOrDefaultAsync();

        if (u == null)
            return null;

        int? assignedBranchId = null;
        string? branchName = null;
        int? mainBranchId = null;
        string? mainBranchName = null;

        // Branches are in the shop's own database. Users.BranchId cannot be a foreign key across databases,
        // so an id that matches no branch of this shop is treated as "not assigned to a branch".
        if (u.TenantId is int tenantId && u.HasDatabase && u.Role != UserRole.SuperAdmin)
        {
            await using var shop = shops.Open(tenantId, u.Tier ?? SubscriptionTier.Micro);

            var branches = await shop.Branches
                .AsNoTracking()
                .Where(b => b.IsMain || b.BranchId == u.BranchId)
                .Select(b => new { b.BranchId, b.Name, b.IsMain })
                .ToListAsync();

            var main = branches.FirstOrDefault(b => b.IsMain);
            mainBranchId = main?.BranchId;
            mainBranchName = main?.Name;

            var assigned = branches.FirstOrDefault(b => b.BranchId == u.BranchId);
            assignedBranchId = assigned?.BranchId;
            branchName = assigned?.Name;
        }

        return new ShopAccess(
            u.UserId,
            u.Role,
            u.IsActive,
            u.TenantId,
            u.TenantName,
            u.Tier,
            u.TenantIsActive,
            u.HasActiveSubscription,
            u.HasDatabase,
            assignedBranchId,
            branchName,
            mainBranchId,
            mainBranchName,
            u.TermsAgreed);
    }
}
