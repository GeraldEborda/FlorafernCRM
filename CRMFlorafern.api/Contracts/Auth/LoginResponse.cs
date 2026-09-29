namespace CRMFlorafern.api.Contracts.Auth;

public class LoginResponse
{
    public int UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;   // "SuperAdmin", "Owner", ...
    public string Token { get; set; } = string.Empty;  // simple session token (Phase 1 only)

    // The user's shop. All null/empty for the SuperAdmin, who belongs to no shop.
    public int? TenantId { get; set; }
    public string? TenantName { get; set; }
    public string? Tier { get; set; }                  // "Micro", "Small", "Enterprise"

    /// <summary>The branch the user works at (their assigned branch, otherwise the shop's main branch).</summary>
    public int? BranchId { get; set; }
    public string? BranchName { get; set; }

    /// <summary>True when the user may only see their own branch's data.</summary>
    public bool IsBranchRestricted { get; set; }

    /// <summary>What the shop's plan includes, e.g. ["MainTransaction", "DataCollection"]. Drives the menu.</summary>
    public List<string> Features { get; set; } = new();

    /// <summary>True for a seeded account that has not changed its password yet.</summary>
    public bool MustChangePassword { get; set; }
}
