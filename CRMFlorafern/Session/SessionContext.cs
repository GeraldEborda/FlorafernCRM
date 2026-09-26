using System;

namespace CRMFlorafern.Session;

public class SessionContext
{
    public int UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public string Token { get; set; } = string.Empty;

    public bool IsSuperAdmin => Role == "SuperAdmin";
    public bool IsOwner => Role == "Owner";
    public bool IsManager => Role == "Manager";
    public bool IsFlorist => Role == "Florist";

    /// <summary>Owner and Manager can edit customers and (de)activate them. Florists cannot.</summary>
    public bool CanManageCustomers => IsOwner || IsManager;
}