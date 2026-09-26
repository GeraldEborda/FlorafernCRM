namespace CRMFlorafern.api.Contracts.Auth;

public class LoginResponse
{
    public int UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;   // "SuperAdmin", "Owner", ...
    public string Token { get; set; } = string.Empty;  // simple session token (Phase 1 only)
}