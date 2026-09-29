using CRMFlorafern.api.Auditing;
using CRMFlorafern.api.Security;
using CRMFlorafern.api.Time;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.domain.Entities;
using CRMFlorafern.domain.Enums;
using CRMFlorafern.infrastructure.data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRMFlorafern.api.Controllers;

/// <summary>
/// Notifications. When the list is requested, the API first creates any new notifications that are due:
///   - a birthday / anniversary in the next 14 days, when "Remind" is on and the customer has agreed
///     to marketing messages (pending ones that no longer qualify are removed)
///   - a customer who has owed money for more than 14 days (a service message: no consent needed)
/// Each one is created only once (DedupeKey).
/// Place in: CRMFlorafern.api/Controllers/NotificationsController.cs
/// </summary>
[ApiController]
[Route("api/notifications")]
[SessionAuth(UserRole.Owner, UserRole.Manager, UserRole.Florist)]
public class NotificationsController : ControllerBase
{
    private const int OverdueAfterDays = 14;

    private readonly CrmDbContext _db;
    private readonly AuditLogger _audit;

    public NotificationsController(CrmDbContext db, AuditLogger audit)
    {
        _db = db;
        _audit = audit;
    }

    // =============================================================
    // GET: api/notifications
    // =============================================================

    [HttpGet]
    public async Task<ActionResult<List<NotificationDto>>> GetAll()
    {
        await SyncAsync();

        var list = await _db.Notifications
            .AsNoTracking()
            .OrderByDescending(n => n.CreatedAt)
            .ThenByDescending(n => n.NotificationId)
            .Take(300)
            .ToListAsync();

        return Ok(list.Select(ReminderHelpers.ToDto).ToList());
    }

    // =============================================================
    // POST: api/notifications/5/read
    // =============================================================

    [HttpPost("{id:int}/read")]
    public async Task<IActionResult> MarkRead(int id)
    {
        var n = await _db.Notifications.FirstOrDefaultAsync(x => x.NotificationId == id);

        if (n == null)
            return NotFound(new { message = "Notification not found." });

        n.IsRead = true;
        await _db.SaveChangesAsync();

        return NoContent();
    }

    // =============================================================
    // POST: api/notifications/mark-all-read
    // =============================================================

    [HttpPost("mark-all-read")]
    public async Task<IActionResult> MarkAllRead()
    {
        var unread = await _db.Notifications.Where(n => !n.IsRead).ToListAsync();

        foreach (var n in unread)
            n.IsRead = true;

        await _db.SaveChangesAsync();

        return Ok(new { count = unread.Count });
    }

    // =============================================================
    // POST: api/notifications/send-pending
    // Marks every pending birthday / anniversary reminder as sent, except
    // those whose occasion has "Remind" off or whose customer has no
    // marketing consent (they stay pending until SyncAsync removes them).
    // =============================================================

    [HttpPost("send-pending")]
    [RequireFeature(Feature.Actions)]   // viewing notifications is on every plan; sending reminders is not
    public async Task<IActionResult> SendPending()
    {
        var remindable = ReminderHelpers.RemindableOccasionIds(_db);
        var occasionTypes = ReminderHelpers.OccasionNotificationTypes;

        var candidates = await _db.Notifications
            .Where(n => n.Status == "pending" && occasionTypes.Contains(n.Type))
            .Select(n => new
            {
                Notification = n,
                Allowed = n.CustomerOccasionId != null && remindable.Contains(n.CustomerOccasionId.Value)
            })
            .ToListAsync();

        var pending = candidates.Where(c => c.Allowed).Select(c => c.Notification).ToList();

        int? userId = HttpContext.Items.TryGetValue(SessionAuthAttribute.UserIdKey, out var uid) && uid is int id
            ? id
            : null;

        foreach (var n in pending)
        {
            n.Status = "sent";
            n.SentAt = DateTime.UtcNow;
            n.IsRead = true;
            n.SentByUserId = userId;
        }

        await _db.SaveChangesAsync();

        if (pending.Count > 0)
        {
            int skipped = candidates.Count - pending.Count;

            await _audit.LogAsync(AuditActions.RemindersSent,
                $"Sent all pending reminders: {pending.Count:N0} sent" +
                (skipped > 0 ? $", {skipped:N0} skipped (Remind off or no consent)." : "."));
        }

        return Ok(new { count = pending.Count, skipped = candidates.Count - pending.Count });
    }

    // =============================================================
    // Creates the notifications that are due but do not exist yet
    // =============================================================

    private async Task SyncAsync()
    {
        DateTime today = ShopClock.Today;   // local (Manila) day
        DateTime nowUtc = DateTime.UtcNow;

        var remindable = ReminderHelpers.RemindableOccasionIds(_db);
        var occasionTypes = ReminderHelpers.OccasionNotificationTypes;

        // ---- pending reminders that no longer qualify ("Remind" turned off, consent withdrawn,
        //      customer deactivated). Deleted, not kept as "skipped": nothing was sent, and removing
        //      the DedupeKey lets the reminder come back if the setting is turned on again. ----

        var stale = await _db.Notifications
            .Where(n => n.Status == "pending" &&
                        occasionTypes.Contains(n.Type) &&
                        (n.CustomerOccasionId == null || !remindable.Contains(n.CustomerOccasionId.Value)))
            .ToListAsync();

        if (stale.Count > 0)
        {
            _db.Notifications.RemoveRange(stale);
            await _db.SaveChangesAsync();
        }

        var existingKeys = (await _db.Notifications
                .Where(n => n.DedupeKey != null)
                .Select(n => n.DedupeKey!)
                .ToListAsync())
            .ToHashSet();

        var toAdd = new List<Notification>();

        // ---- upcoming birthdays / anniversaries ----

        var occasions = await (
            from o in _db.CustomerOccasions.AsNoTracking()
            join c in _db.Customers.AsNoTracking() on o.CustomerId equals c.CustomerId
            where remindable.Contains(o.CustomerOccasionId)
            select new
            {
                o.CustomerOccasionId,
                o.CustomerId,
                o.OccasionType,
                o.PersonAssociated,
                o.OccasionDate,
                c.FirstName,
                c.LastName
            })
            .ToListAsync();

        foreach (var o in occasions)
        {
            DateTime next = ReminderHelpers.NextOccurrence(o.OccasionDate, today);
            int days = (next - today).Days;

            if (days > ReminderHelpers.ReminderWindowDays)
                continue;

            string key = $"occ:{o.CustomerOccasionId}:{next.Year}";

            if (!existingKeys.Add(key))
                continue;

            string type = ReminderHelpers.NotificationType(o.OccasionType);

            toAdd.Add(new Notification
            {
                Type = type,
                Title = ReminderHelpers.NotificationTitle(type),
                Message = ReminderHelpers.DescribeOccasion(
                    $"{o.FirstName} {o.LastName}".Trim(), o.PersonAssociated, o.OccasionType, next, days),
                CustomerId = o.CustomerId,
                CustomerOccasionId = o.CustomerOccasionId,
                Status = "pending",
                IsRead = false,
                CreatedAt = nowUtc,
                DedupeKey = key
            });
        }

        // ---- overdue balances ----

        var oldestUnpaid = await _db.SalesTransactions.NotVoided()
            .AsNoTracking()
            .Where(s => s.RemainingBalance > 0m)
            .GroupBy(s => s.CustomerId)
            .Select(g => new { CustomerId = g.Key, Oldest = g.Min(s => s.TransactionDate) })
            .ToListAsync();

        var owing = await _db.Customers
            .AsNoTracking()
            .Where(c => c.OutstandingBalance > 0m)   // inactive customers too: the money is still owed
            .Select(c => new { c.CustomerId, c.FirstName, c.LastName, c.OutstandingBalance })
            .ToListAsync();

        foreach (var c in owing)
        {
            var since = oldestUnpaid.FirstOrDefault(x => x.CustomerId == c.CustomerId);
            if (since == null)
                continue;

            int daysOwed = (int)(nowUtc - since.Oldest).TotalDays;

            if (daysOwed < OverdueAfterDays)
                continue;

            string key = $"bal:{c.CustomerId}:{today:yyyyMM}";

            if (!existingKeys.Add(key))
                continue;

            toAdd.Add(new Notification
            {
                Type = "Balance",
                Title = "Overdue Balance",
                Message =
                    $"{c.FirstName} {c.LastName}".Trim() +
                    $" has an unpaid balance of \u20B1{c.OutstandingBalance:N0} for {daysOwed} days.",
                CustomerId = c.CustomerId,
                Status = "pending",
                IsRead = false,
                CreatedAt = nowUtc,
                DedupeKey = key
            });
        }

        if (toAdd.Count > 0)
        {
            _db.Notifications.AddRange(toAdd);

            try
            {
                await _db.SaveChangesAsync();
            }
            catch (DbUpdateException ex) when (IsDuplicateKey(ex))
            {
                // Another request (e.g. a second window opening Notifications at the same moment) created
                // the same notifications first; the unique (TenantId, DedupeKey) index kept one of each.
                foreach (var n in toAdd)
                    _db.Entry(n).State = EntityState.Detached;
            }
        }
    }

    /// <summary>SQL Server unique index / constraint violation (2601 / 2627).</summary>
    private static bool IsDuplicateKey(DbUpdateException ex) =>
        ex.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 };
}
