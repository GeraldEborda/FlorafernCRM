using CRMFlorafern.api.Security;
using CRMFlorafern.domain.Entities;
using CRMFlorafern.infrastructure.data;
using CRMFlorafern.infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace CRMFlorafern.api.Auditing;

/// <summary>
/// Writes audit log entries. Call it after the action has been saved:
///
///   await _audit.LogAsync(AuditActions.SaleCreated, $"TXN-000123 · ₱1,200.00", "Sale", sale.SalesTransactionId);
///
/// The signed-in user and their shop are taken from the request. Failing to write the log never
/// fails the request: the action already happened, so the error is only reported to the server log.
/// </summary>
public class AuditLogger
{
    private readonly CrmDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly IHttpContextAccessor _http;
    private readonly ILogger<AuditLogger> _logger;

    public AuditLogger(CrmDbContext db, ITenantContext tenant, IHttpContextAccessor http, ILogger<AuditLogger> logger)
    {
        _db = db;
        _tenant = tenant;
        _http = http;
        _logger = logger;
    }

    /// <summary>
    /// Logs an action by the signed-in user. tenantId: the shop it concerns, when that is not the
    /// user's own shop (the Super Admin changing a shop's plan). actingUserId: who did it, for work that
    /// finishes after the request has ended (sending a campaign's emails).
    /// </summary>
    public async Task LogAsync(string action, string details, string? entityType = null, int? entityId = null, int? tenantId = null,
        int? actingUserId = null)
    {
        int? userId = actingUserId
            ?? (_http.HttpContext?.Items.TryGetValue(SessionAuthAttribute.UserIdKey, out var uid) == true && uid is int id
                ? id
                : null);

        var user = userId is int u
            ? await _db.Users.AsNoTracking()
                .Where(x => x.UserId == u)
                .Select(x => new { Name = (x.FirstName + " " + x.LastName).Trim(), x.Username, Role = x.Role.ToString() })
                .FirstOrDefaultAsync()
            : null;

        await WriteAsync(new AuditLog
        {
            TenantId = tenantId ?? _tenant.TenantId,
            UserId = userId,
            UserName = user == null ? "Unknown" : $"{user.Name} ({user.Username})",
            Role = user?.Role ?? string.Empty,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            Details = details
        });
    }

    /// <summary>Logs a sign-in attempt, before anyone is signed in. user is null when the username does not exist.</summary>
    public Task LogSignInAsync(string action, User? user, string attemptedUsername, string details) =>
        WriteAsync(new AuditLog
        {
            TenantId = user?.TenantId,
            UserId = user?.UserId,
            UserName = user == null ? attemptedUsername : $"{user.FullName} ({user.Username})",
            Role = user?.Role.ToString() ?? string.Empty,
            Action = action,
            EntityType = "User",
            EntityId = user?.UserId,
            Details = details
        });

    private async Task WriteAsync(AuditLog entry)
    {
        entry.UserName = Truncate(entry.UserName, 150);
        entry.Details = Truncate(entry.Details, 500);

        try
        {
            _db.AuditLogs.Add(entry);
            await _db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _db.Entry(entry).State = EntityState.Detached;
            _logger.LogError(ex, "Could not write audit log entry {Action}", entry.Action);
        }
    }

    private static string Truncate(string text, int max) =>
        text.Length <= max ? text : text[..(max - 1)] + "…";
}
