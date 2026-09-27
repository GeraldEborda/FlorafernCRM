using System;

namespace CRMFlorafern.domain.Dtos;

// Staff management (Users screen). The Owner manages Manager and Florist accounts; Managers can view.

/// <summary>One staff account of the shop.</summary>
public class StaffUserDto
{
    public int UserId { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string ContactNumber { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public bool IsActive { get; set; }

    /// <summary>Null = all branches.</summary>
    public int? BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }
    public DateTime? LastLoginAt { get; set; }
}

public class CreateStaffRequest
{
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string ContactNumber { get; set; } = string.Empty;

    /// <summary>"Manager" or "Florist".</summary>
    public string Role { get; set; } = "Florist";

    /// <summary>Enterprise shops only; null = all branches.</summary>
    public int? BranchId { get; set; }

    public string Password { get; set; } = string.Empty;
}

public class UpdateStaffRequest
{
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string ContactNumber { get; set; } = string.Empty;

    /// <summary>"Manager" or "Florist". Ignored for the Owner.</summary>
    public string Role { get; set; } = "Florist";

    /// <summary>Enterprise shops only; null = all branches. Ignored for the Owner.</summary>
    public int? BranchId { get; set; }
}

public class SetUserStatusRequest
{
    public bool IsActive { get; set; }
}

public class ResetPasswordRequest
{
    public string NewPassword { get; set; } = string.Empty;
}
