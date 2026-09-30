using CRMFlorafern.domain.Entities;
using CRMFlorafern.infrastructure.Tenancy;

namespace CRMFlorafern.api.Security;

/// <summary>
/// Which branch's sales a request may see. Staff assigned to one branch always get their own branch,
/// whatever they ask for; everyone else gets the branch they asked for, or all branches (null).
/// The shop filter in TenantDbContext still applies, so a branch of another shop matches nothing.
///
///   var branchId = BranchScope.Resolve(_tenant, requestedBranchId);
///   var sales = _db.SalesTransactions.InBranch(branchId);
/// </summary>
public static class BranchScope
{
    public static int? Resolve(ITenantContext tenant, int? requestedBranchId) =>
        tenant.IsBranchRestricted ? tenant.BranchId : requestedBranchId;

    public static IQueryable<SalesTransaction> InBranch(this IQueryable<SalesTransaction> sales, int? branchId) =>
        branchId is int id ? sales.Where(s => s.BranchId == id) : sales;
}
