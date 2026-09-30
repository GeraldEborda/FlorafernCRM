using CRMFlorafern.api.Auditing;
using CRMFlorafern.api.Contracts.Auth;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.api.Security;
using CRMFlorafern.domain.Entities;
using CRMFlorafern.domain.Enums;
using CRMFlorafern.domain.Tenancy;
using CRMFlorafern.infrastructure.data;
using CRMFlorafern.infrastructure.Security;
using CRMFlorafern.infrastructure.Tenancy;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRMFlorafern.api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    // Accounts are in the master database, so sign-in works before the shop is known.
    private readonly MasterDbContext _db;
    private readonly ITenantDbFactory _shops;
    private readonly AuditLogger _audit;

    public AuthController(MasterDbContext db, ITenantDbFactory shops, AuditLogger audit)
    {
        _db = db;
        _shops = shops;
        _audit = audit;
    }

    [HttpPost("login")]
    public async Task<ActionResult<LoginResponse>> Login([FromBody] LoginRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Username) || string.IsNullOrWhiteSpace(req.Password))
            return BadRequest(new { message = "Username and password are required." });

        var user = await _db.Users
            .FirstOrDefaultAsync(u => u.Username == req.Username);

        // Locked after too many wrong passwords: refused even with the right one. 429 (not 401), because
        // the app replaces a 401's message with "Invalid username or password."
        if (LoginThrottle.IsLocked(req.Username, out var wait))
        {
            await _audit.LogSignInAsync(AuditActions.LoginFailed, user, req.Username, "Account locked (too many failed attempts).");
            return StatusCode(StatusCodes.Status429TooManyRequests, new { message = LoginThrottle.LockedMessage(wait) });
        }

        // Unknown usernames count too, so a lockout does not reveal which usernames exist.
        if (user is null || !user.IsActive)
        {
            await _audit.LogSignInAsync(AuditActions.LoginFailed, user, req.Username,
                user is null ? "Unknown username." : "Account is deactivated.");
            await RecordFailureAsync(user, req.Username);
            return Unauthorized(new { message = "Invalid credentials." });
        }

        if (!PasswordHasher.Verify(req.Password, user.PasswordHash, user.PasswordSalt))
        {
            await _audit.LogSignInAsync(AuditActions.LoginFailed, user, req.Username, "Wrong password.");
            await RecordFailureAsync(user, req.Username);
            return Unauthorized(new { message = "Invalid credentials." });
        }

        LoginThrottle.Reset(req.Username);

        // Correct password, but the shop is deactivated or its subscription has expired.
        var access = await ShopAccess.LoadAsync(_db, _shops, user.UserId);
        if (access is null)
            return Unauthorized(new { message = "Invalid credentials." });

        if (access.DenialReason is string reason)
        {
            await _audit.LogSignInAsync(AuditActions.LoginFailed, user, req.Username, reason);
            return StatusCode(StatusCodes.Status403Forbidden, new { message = reason });
        }

        user.LastLoginAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        var token = SessionStore.Create(user.UserId);

        await _audit.LogSignInAsync(AuditActions.Login, user, req.Username,
            access.IsSuperAdmin ? "Signed in as Super Admin." : $"Signed in to {access.TenantName}.");

        return Ok(BuildResponse(user, access, token));
    }

    // No SessionAuth here today; [AllowWithoutTerms] keeps sign-out and me open to a user who declined the
    // terms even if SessionAuth is ever added to this controller.
    [HttpPost("logout")]
    [AllowWithoutTerms]
    public IActionResult Logout([FromHeader(Name = "X-Session-Token")] string? token)
    {
        if (!string.IsNullOrEmpty(token)) SessionStore.Remove(token);
        return NoContent();
    }

    [HttpGet("me")]
    [AllowWithoutTerms]
    public async Task<ActionResult<LoginResponse>> Me([FromHeader(Name = "X-Session-Token")] string? token)
    {
        if (string.IsNullOrEmpty(token) || !SessionStore.TryGet(token, out var userId))
            return Unauthorized();

        var user = await _db.Users.FindAsync(userId);
        if (user is null || !user.IsActive) return Unauthorized();

        var access = await ShopAccess.LoadAsync(_db, _shops, userId);
        if (access is null) return Unauthorized();

        if (access.DenialReason is string reason)
            return StatusCode(StatusCodes.Status403Forbidden, new { message = reason });

        return Ok(BuildResponse(user, access, token));
    }

    /// <summary>Counts a failed sign-in; logs it when this failure locks the username.</summary>
    private async Task RecordFailureAsync(User? user, string username)
    {
        if (LoginThrottle.RecordFailure(username))
        {
            await _audit.LogSignInAsync(AuditActions.AccountLocked, user, username,
                $"Locked for {LoginThrottle.LockDuration.TotalMinutes:0} minutes after {LoginThrottle.MaxFailures} failed sign-in attempts.");
        }
    }

    private static LoginResponse BuildResponse(User user, ShopAccess access, string token) => new()
    {
        UserId = user.UserId,
        FullName = user.FullName,
        Username = user.Username,
        Role = user.Role.ToString(),
        Token = token,
        TenantId = access.TenantId,
        TenantName = access.TenantName,
        Tier = access.Tier?.ToString(),
        BranchId = access.IsSuperAdmin ? null : access.WorkingBranchId,
        BranchName = access.IsSuperAdmin ? null : access.WorkingBranchName,
        IsBranchRestricted = access.IsBranchRestricted,
        Features = access.Tier is SubscriptionTier tier
            ? TierFeatures.For(tier).Select(f => f.ToString()).ToList()
            : new List<string>(),
        MustChangePassword = user.MustChangePassword
    };
}