using CRMFlorafern.api.Contracts.Auth;
using CRMFlorafern.domain.Enums;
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

        user.LastLoginAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        var token = SessionStore.Create(user.UserId);

        return Ok(new LoginResponse
        {
            UserId = user.UserId,
            FullName = user.FullName,
            Username = user.Username,
            Role = user.Role.ToString(),
            Token = token
        });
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

        return Ok(new LoginResponse
        {
            UserId = user.UserId,
            FullName = user.FullName,
            Username = user.Username,
            Role = user.Role.ToString(),
            Token = token
        });
    }
}