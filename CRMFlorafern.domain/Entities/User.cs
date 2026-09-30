using System;
using System.Collections.Generic;
using System.Text;

using CRMFlorafern.domain.Enums;

namespace CRMFlorafern.domain.Entities;

public class User
{
    public int UserId { get; set; }

    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;

    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;

    // Never store plain passwords.
    public string PasswordHash { get; set; } = string.Empty;
    public string PasswordSalt { get; set; } = string.Empty;

    public UserRole Role { get; set; } = UserRole.Florist; // default value

    /// <summary>The shop this user works for. Null only for the SuperAdmin, who belongs to no shop.</summary>
    public int? TenantId { get; set; }

    /// <summary>
    /// The branch this user is assigned to. Null = all branches of the shop (e.g. the Owner).
    /// The branch is a row in the shop's own database (users are in the master database), so this is
    /// not a foreign key: the API checks the branch exists in that shop before assigning it.
    /// </summary>
    public int? BranchId { get; set; }

    public Tenant? Tenant { get; set; }

    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastLoginAt { get; set; }

    public string FullName => $"{FirstName} {LastName}".Trim();

    public string ContactNumber { get; set; } = string.Empty;

    /// <summary>The Terms & Conditions version this user last agreed to (e.g. "1.2").</summary>
    public string? TermsVersion { get; set; }

    /// <summary>When the user agreed to TermsVersion. Null = has not agreed yet.</summary>
    public DateTime? TermsAgreedAt { get; set; }

    /// <summary>
    /// The password was set by someone else (a seeded account); the app makes the user change it at
    /// the next sign-in, before opening the main window. Cleared by a successful password change.
    /// </summary>
    public bool MustChangePassword { get; set; }
}