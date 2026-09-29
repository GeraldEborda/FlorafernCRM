using CRMFlorafern.domain.Entities;
using CRMFlorafern.infrastructure.data;
using Microsoft.EntityFrameworkCore;

namespace CRMFlorafern.api.Staff;

/// <summary>
/// Putting a staff member at a branch, the same way from the Users screen (UsersController.UpdateStaff)
/// and the Branches screen (BranchesController.AssignStaff): the same checks, and the same audit entry.
/// </summary>
internal static class StaffBranches
{
    /// <summary>The branch to assign (null = all branches), or why it cannot be used.</summary>
    public static async Task<(Branch? Branch, string? Error)> ResolveAsync(CrmDbContext db, int? branchId)
    {
        if (branchId is not int id)
            return (null, null);

        // Branches are tenant-filtered, so another shop's branch is simply not found.
        var branch = await db.Branches.FirstOrDefaultAsync(b => b.BranchId == id);

        if (branch == null)
            return (null, "Branch not found.");

        if (!branch.IsActive)
            return (null, $"{branch.Name} is inactive. Choose another branch.");

        return (branch, null);
    }

    public static void Assign(User user, Branch? branch)
    {
        user.BranchId = branch?.BranchId;
        user.Branch = branch;
    }

    /// <summary>The StaffUpdated audit text: "Edited Mia Villanueva (toril.florist): Florist, Toril Branch."</summary>
    public static string AuditDetails(User user, string branchName) =>
        $"Edited {user.FullName} ({user.Username}): {user.Role}, {branchName}.";
}
