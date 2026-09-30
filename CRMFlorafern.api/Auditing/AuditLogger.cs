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
/// Where an entry goes:
///   - what a shop's own staff do (sales, customers, payments, sign-ins...)  -> that shop's database
///   - what the Super Admin does (shops, plans, owner password resets, platform report exports), and
///     sign-in attempts that belong to no shop                                -> the master database
///
/// The signed-in user and their shop are taken from the request. Failing to write the log never
/// fails the request: the action already happened, so the error is only reported to the server log.
/// </summary>
public class AuditLogger
{
    private readonly MasterDbContext _master;
    private readonly TenantDbContext _shop;
    private readonly ITenantContext _tenant;
    private readonly ITenantDbFactory _shops;
    private readonly IHttpContextAccessor _http;
    private readonly ILogger<AuditLogger> _logger;

    public AuditLogger(MasterDbContext master, TenantDbContext shop, ITenantContext tenant, ITenantDbFactory shops,
        IHttpContextAccessor http, ILogger<AuditLogger> logger)
    {
        _master = master;
        _shop = shop;
        _tenant = tenant;
        _shops = shops;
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

        // Accounts are in the master database.
        var user = userId is int u
            ? await _master.Users.AsNoTracking()
                .Where(x => x.UserId == u)
                .Select(x => new { Name = (x.FirstName + " " + x.LastName).Trim(), x.Username, Role = x.Role.ToString() })
                .FirstOrDefaultAsync()
            : null;

        var entry = new AuditLog
        {
            TenantId = tenantId ?? _tenant.TenantId,
            UserId = userId,
            UserName = user == null ? "Unknown" : $"{user.Name} ({user.Username})",
            Role = user?.Role ?? string.Empty,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            Details = details
        };

        // A shop's own action goes into that shop's database; anything else is the platform's.
        if (_tenant.TenantId is int shopId && entry.TenantId == shopId)
            await WriteAsync(_shop, entry);
        else
            await WriteAsync(_master, entry);
    }

    /// <summary>Logs a sign-in attempt, before anyone is signed in. user is null when the username does not exist.</summary>
    public async Task LogSignInAsync(string action, User? user, string attemptedUsername, string details)
    {
        var entry = new AuditLog
        {
            TenantId = user?.TenantId,
            UserId = user?.UserId,
            UserName = user == null ? attemptedUsername : $"{user.FullName} ({user.Username})",
            Role = user?.Role.ToString() ?? string.Empty,
            Action = action,
            EntityType = "User",
            EntityId = user?.UserId,
            Details = details
        };

        // A shop's staff signing in belongs to that shop's log. The request has no shop yet, so its
        // database is opened by the account's own TenantId. Unknown usernames and the Super Admin: master.
        if (user?.TenantId is int shopId)
        {
            try
            {
                await using var shop = _shops.Open(shopId);
                Prepare(entry);
                shop.AuditLogs.Add(entry);
                await shop.SaveChangesAsync();
                return;
            }
            catch (Exception ex)
            {
                // E.g. the shop has no database yet: keep the entry with the platform's instead of losing it.
                _logger.LogWarning(ex, "Could not write sign-in entry {Action} to shop {TenantId}; writing it to the master log", action, shopId);
                entry.AuditLogId = 0;
            }
        }

        await WriteAsync(_master, entry);
    }

    private async Task WriteAsync(DbContext db, AuditLog entry)
    {
        Prepare(entry);

        try
        {
            db.Add(entry);
            await db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            db.Entry(entry).State = EntityState.Detached;
            _logger.LogError(ex, "Could not write audit log entry {Action}", entry.Action);
        }
    }

    private static void Prepare(AuditLog entry)
    {
        entry.UserName = Truncate(entry.UserName, 150);
        entry.Details = Truncate(entry.Details, 500);
    }

    private static string Truncate(string text, int max) =>
        text.Length <= max ? text : text[..(max - 1)] + "…";
}
