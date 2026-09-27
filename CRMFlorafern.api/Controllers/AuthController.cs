using CRMFlorafern.api.Contracts.Auth;
using CRMFlorafern.api.Security;
using CRMFlorafern.domain.Entities;
using CRMFlorafern.domain.Enums;
using CRMFlorafern.domain.Tenancy;
using CRMFlorafern.infrastructure.data;
using CRMFlorafern.infrastructure.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRMFlorafern.api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly CrmDbContext _db;

    public AuthController(CrmDbContext db) => _db = db;

    [HttpPost("login")]
    public async Task<ActionResult<LoginResponse>> Login([FromBody] LoginRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Username) || string.IsNullOrWhiteSpace(req.Password))
            return BadRequest(new { message = "Username and password are required." });

        var user = await _db.Users
            .FirstOrDefaultAsync(u => u.Username == req.Username);

        if (user is null || !user.IsActive)
            return Unauthorized(new { message = "Invalid credentials." });

        if (!PasswordHasher.Verify(req.Password, user.PasswordHash, user.PasswordSalt))
            return Unauthorized(new { message = "Invalid credentials." });

        // Correct password, but the shop is deactivated or its subscription has expired.
        var access = await ShopAccess.LoadAsync(_db, user.UserId);
        if (access is null)
            return Unauthorized(new { message = "Invalid credentials." });

        if (access.DenialReason is string reason)
            return StatusCode(StatusCodes.Status403Forbidden, new { message = reason });

        user.LastLoginAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        var token = SessionStore.Create(user.UserId);

        return Ok(BuildResponse(user, access, token));
    }

    [HttpPost("logout")]
    public IActionResult Logout([FromHeader(Name = "X-Session-Token")] string? token)
    {
        if (!string.IsNullOrEmpty(token)) SessionStore.Remove(token);
        return NoContent();
    }

    [HttpGet("me")]
    public async Task<ActionResult<LoginResponse>> Me([FromHeader(Name = "X-Session-Token")] string? token)
    {
        if (string.IsNullOrEmpty(token) || !SessionStore.TryGet(token, out var userId))
            return Unauthorized();

        var user = await _db.Users.FindAsync(userId);
        if (user is null || !user.IsActive) return Unauthorized();

        var access = await ShopAccess.LoadAsync(_db, userId);
        if (access is null) return Unauthorized();

        if (access.DenialReason is string reason)
            return StatusCode(StatusCodes.Status403Forbidden, new { message = reason });

        return Ok(BuildResponse(user, access, token));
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
            : new List<string>()
    };
}