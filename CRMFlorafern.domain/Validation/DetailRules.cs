using System.Linq;
using System.Net.Mail;

namespace CRMFlorafern.domain.Validation;

/// <summary>
/// Rules for people's details, shared so every screen accepts the same values: staff accounts
/// (UsersController), the Owner created with a new shop (AdminController), the signed-in user's own
/// profile (AccountController), customers (CustomersController) and the seeded Super Admin.
/// Each method returns an error message, or null when the value is fine.
/// </summary>
public static class DetailRules
{
    /// <summary>Column sizes of Users (TenantDbContext).</summary>
    public const int NameMax = 100, UsernameMax = 100, UserEmailMax = 200, ContactMax = 30;

    /// <summary>An optional email address: empty, or a single valid address of at most maxLength characters.</summary>
    public static string? Email(string? email, int maxLength = UserEmailMax)
    {
        string e = (email ?? string.Empty).Trim();

        if (e.Length == 0)
            return null;

        if (e.Length > maxLength)
            return $"Email must be {maxLength} characters or fewer.";

        if (!MailAddress.TryCreate(e, out var parsed) || parsed.Address != e)
            return "Please enter a valid email address.";

        return null;
    }

    /// <summary>A sign-in name: 3-100 characters, no spaces (usernames are unique across all shops).</summary>
    public static string? Username(string? username)
    {
        string u = (username ?? string.Empty).Trim();

        if (u.Length < 3 || u.Length > UsernameMax || u.Any(char.IsWhiteSpace))
            return "Username must be 3-100 characters with no spaces.";

        return null;
    }

    /// <summary>A user's name, email and contact number (first and last name are required).</summary>
    public static string? UserDetails(string? first, string? last, string? email, string? contact)
    {
        first = (first ?? string.Empty).Trim();
        last = (last ?? string.Empty).Trim();
        contact = (contact ?? string.Empty).Trim();

        if (first.Length == 0) return "First name is required.";
        if (first.Length > NameMax) return "First name must be 100 characters or fewer.";
        if (last.Length == 0) return "Last name is required.";
        if (last.Length > NameMax) return "Last name must be 100 characters or fewer.";
        if (Email(email) is string emailError) return emailError;
        if (contact.Length > ContactMax) return "Contact number must be 30 characters or fewer.";

        return null;
    }
}
