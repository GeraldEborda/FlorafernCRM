using CRMFlorafern.api.Security;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.domain.Enums;
using CRMFlorafern.infrastructure.data;
using CRMFlorafern.infrastructure.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRMFlorafern.api.Controllers;

/// <summary>
/// The signed-in user's own account: profile, password, and Terms &amp; Conditions.
/// A separate controller from AuthController so nothing there needs to be touched.
/// Place in: CRMFlorafern.api/Controllers/AccountController.cs
/// </summary>
[ApiController]
[Route("api/account")]
[SessionAuth(UserRole.SuperAdmin, UserRole.Owner, UserRole.Manager, UserRole.Florist)]
public class AccountController : ControllerBase
{
    // Keep this in sync with TermsForm's display; bump the version whenever the wording changes.
    private const string TermsVersion = "1.2";
    private const string TermsEffectiveDate = "October 1, 2025";

    private readonly CrmDbContext _db;

    public AccountController(CrmDbContext db)
    {
        _db = db;
    }

    // =============================================================
    // GET: api/account/me
    // =============================================================

    [HttpGet("me")]
    public async Task<ActionResult<ProfileDto>> GetMe()
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.UserId == CurrentUserId());

        if (user == null)
            return NotFound(new { message = "Account not found." });

        return Ok(ToProfile(user));
    }

    // =============================================================
    // PUT: api/account/profile
    // =============================================================

    [HttpPut("profile")]
    public async Task<ActionResult<ProfileDto>> UpdateProfile([FromBody] UpdateProfileRequest request)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.UserId == CurrentUserId());

        if (user == null)
            return NotFound(new { message = "Account not found." });

        string first = (request.FirstName ?? string.Empty).Trim();
        string last = (request.LastName ?? string.Empty).Trim();
        string email = (request.Email ?? string.Empty).Trim();
        string contact = (request.ContactNumber ?? string.Empty).Trim();

        if (first.Length == 0) return BadRequest(new { message = "First name is required." });
        if (first.Length > 100) return BadRequest(new { message = "First name must be 100 characters or fewer." });
        if (last.Length == 0) return BadRequest(new { message = "Last name is required." });
        if (last.Length > 100) return BadRequest(new { message = "Last name must be 100 characters or fewer." });

        if (email.Length > 0 && !email.Contains('@'))
            return BadRequest(new { message = "Please enter a valid email address." });

        if (contact.Length > 30)
            return BadRequest(new { message = "Contact number must be 30 characters or fewer." });

        user.FirstName = first;
        user.LastName = last;
        user.Email = email;
        user.ContactNumber = contact;

        await _db.SaveChangesAsync();

        return Ok(ToProfile(user));
    }

    // =============================================================
    // POST: api/account/change-password
    // =============================================================

    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.UserId == CurrentUserId());

        if (user == null)
            return NotFound(new { message = "Account not found." });

        string current = request.CurrentPassword ?? string.Empty;
        string next = request.NewPassword ?? string.Empty;
        string confirm = request.ConfirmPassword ?? string.Empty;

        if (current.Length == 0)
            return BadRequest(new { message = "Please enter your current password." });

        if (!PasswordHasher.Verify(current, user.PasswordHash, user.PasswordSalt))
            return BadRequest(new { message = "Your current password is incorrect." });

        if (next.Length < 8)
            return BadRequest(new { message = "The new password must be at least 8 characters." });

        if (next != confirm)
            return BadRequest(new { message = "The new password and confirmation do not match." });

        if (next == current)
            return BadRequest(new { message = "The new password must be different from the current password." });

        var (hash, salt) = PasswordHasher.Hash(next);
        user.PasswordHash = hash;
        user.PasswordSalt = salt;
        user.MustChangePassword = false;

        await _db.SaveChangesAsync();

        // Sign out the account everywhere else (other PCs, a stolen token); this window stays signed in.
        SessionStore.RemoveAllForUser(user.UserId, keepToken: Request.Headers["X-Session-Token"].FirstOrDefault());

        return NoContent();
    }

    // =============================================================
    // GET: api/account/terms
    // =============================================================

    [HttpGet("terms")]
    public async Task<ActionResult<TermsDto>> GetTerms()
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.UserId == CurrentUserId());

        if (user == null)
            return NotFound(new { message = "Account not found." });

        return Ok(BuildTerms(user));
    }

    // =============================================================
    // POST: api/account/agree-terms
    // =============================================================

    [HttpPost("agree-terms")]
    public async Task<ActionResult<TermsDto>> AgreeToTerms()
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.UserId == CurrentUserId());

        if (user == null)
            return NotFound(new { message = "Account not found." });

        user.TermsVersion = TermsVersion;
        user.TermsAgreedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        return Ok(BuildTerms(user));
    }

    // =============================================================
    // helpers
    // =============================================================

    private int CurrentUserId() =>
        HttpContext.Items.TryGetValue(SessionAuthAttribute.UserIdKey, out var uid) && uid is int id ? id : 0;

    private static ProfileDto ToProfile(domain.Entities.User u) => new()
    {
        UserId = u.UserId,
        FirstName = u.FirstName,
        LastName = u.LastName,
        Email = u.Email ?? string.Empty,
        ContactNumber = u.ContactNumber ?? string.Empty,
        Role = u.Role.ToString(),
        TermsAgreed = u.TermsAgreedAt.HasValue && u.TermsVersion == TermsVersion,
        TermsAgreedAt = u.TermsAgreedAt
    };

    private static TermsDto BuildTerms(domain.Entities.User u) => new()
    {
        Version = TermsVersion,
        EffectiveDate = TermsEffectiveDate,
        TermsAgreed = u.TermsAgreedAt.HasValue && u.TermsVersion == TermsVersion,
        TermsAgreedAt = u.TermsAgreedAt,
        Sections = new List<TermsSectionDto>
        {
            new()
            {
                Heading = "1. Acceptance of Terms",
                Body = "By accessing or using the Florafern CRM platform, you agree to be bound by these " +
                       "Terms and Conditions. If you do not agree with any part of these terms, you may not " +
                       "access the service. These terms apply to all users of the platform, including owners, " +
                       "managers, florists, and administrative staff."
            },
            new()
            {
                Heading = "2. Description of Service",
                Body = "Florafern CRM is a cloud-based customer relationship management system designed for " +
                       "flower shop businesses in the Philippines. The platform provides tools for customer " +
                       "management, sales transactions, loyalty programs, marketing campaigns, credit tracking, " +
                       "and business reporting."
            },
            new()
            {
                Heading = "3. Data Privacy Compliance",
                Body = "Florafern CRM complies with the Philippines Data Privacy Act of 2012 (Republic Act No. " +
                       "10173). All personal data collected through the platform is processed for legitimate " +
                       "business purposes only. Users are responsible for obtaining proper consent from their " +
                       "customers before collecting and storing personal information. Data collected includes " +
                       "customer names, contact information, purchase history, and occasion dates."
            },
            new()
            {
                Heading = "4. User Responsibilities",
                Body = "Users are responsible for maintaining the confidentiality of their login credentials. " +
                       "Each user account must be used only by the designated individual. Unauthorized sharing " +
                       "of accounts is prohibited. Users must accurately record all customer transactions and " +
                       "handle all customer data responsibly."
            }
        }
    };
}
