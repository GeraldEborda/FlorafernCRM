using CRMFlorafern.api.Auditing;
using CRMFlorafern.api.Security;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.domain.Enums;
using CRMFlorafern.domain.Validation;
using CRMFlorafern.infrastructure.data;
using CRMFlorafern.infrastructure.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRMFlorafern.api.Controllers;

/// <summary>
/// The signed-in user's own account: profile, password, and Terms &amp; Conditions.
/// A separate controller from AuthController so nothing there needs to be touched.
/// </summary>
[ApiController]
[Route("api/account")]
[SessionAuth(UserRole.SuperAdmin, UserRole.Owner, UserRole.Manager, UserRole.Florist)]
public class AccountController : ControllerBase
{
    // Shared with SessionAuth, which blocks everything else until they are accepted (TermsOfUse).
    private const string TermsVersion = TermsOfUse.CurrentVersion;
    private const string TermsEffectiveDate = TermsOfUse.EffectiveDate;

    // The signed-in user's own account row: accounts are in the master database.
    private readonly MasterDbContext _db;
    private readonly AuditLogger _audit;

    public AccountController(MasterDbContext db, AuditLogger audit)
    {
        _db = db;
        _audit = audit;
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

        // Same rules as staff accounts (DetailRules).
        if (DetailRules.UserDetails(first, last, email, contact) is string error)
            return BadRequest(new { message = error });

        var changed = new List<string>();
        if (user.FirstName != first || user.LastName != last) changed.Add("name");
        if (user.Email != email) changed.Add("email");
        if (user.ContactNumber != contact) changed.Add("contact number");

        user.FirstName = first;
        user.LastName = last;
        user.Email = email;
        user.ContactNumber = contact;

        await _db.SaveChangesAsync();

        if (changed.Count > 0)
        {
            await _audit.LogAsync(AuditActions.ProfileUpdated,
                $"{user.FullName} ({user.Username}) updated their own {string.Join(", ", changed)}.", "User", user.UserId);
        }

        return Ok(ToProfile(user));
    }

    // =============================================================
    // POST: api/account/change-password
    // =============================================================

    [HttpPost("change-password")]
    [AllowWithoutTerms]   // a new account changes its password before the terms screen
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

        // Never the password itself.
        await _audit.LogAsync(AuditActions.PasswordChanged,
            $"{user.FullName} ({user.Username}) changed their own password; their other sessions were signed out.",
            "User", user.UserId);

        return NoContent();
    }

    // =============================================================
    // GET: api/account/terms
    // =============================================================

    [HttpGet("terms")]
    [AllowWithoutTerms]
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
    [AllowWithoutTerms]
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
