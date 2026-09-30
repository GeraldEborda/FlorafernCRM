using CRMFlorafern.api.Email;
using CRMFlorafern.api.Auditing;
using CRMFlorafern.api.Messaging;
using CRMFlorafern.api.Security;
using CRMFlorafern.api.Time;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.domain.Entities;
using CRMFlorafern.domain.Enums;
using CRMFlorafern.domain.Occasions;
using CRMFlorafern.infrastructure.data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRMFlorafern.api.Controllers;

/// <summary>
/// Occasions &amp; Reminders: birthdays and anniversaries with their next date and reminder status.
/// A reminder can only be sent when "Remind" is on and the customer has agreed to marketing messages.
/// </summary>
[ApiController]
[Route("api/occasions")]
[SessionAuth(UserRole.Owner, UserRole.Manager, UserRole.Florist)]
public class OccasionsController : ControllerBase
{
    private readonly TenantDbContext _db;
    private readonly MasterDbContext _master;   // accounts and the shop's name (master database)
    private readonly AuditLogger _audit;
    private readonly IEmailSender _email;

    public OccasionsController(TenantDbContext db, MasterDbContext master, AuditLogger audit, IEmailSender email)
    {
        _db = db;
        _master = master;
        _audit = audit;
        _email = email;
    }

    // =============================================================
    // GET: api/occasions   (all occasions of active customers, soonest first)
    // =============================================================

    [HttpGet]
    public async Task<ActionResult<List<OccasionReminderDto>>> GetAll()
    {
        DateTime today = ShopClock.Today;   // local (Manila) day

        var rows = await (
            from o in _db.CustomerOccasions.AsNoTracking()
            join c in _db.Customers.AsNoTracking() on o.CustomerId equals c.CustomerId
            where c.IsActive
            select new
            {
                o.CustomerOccasionId,
                o.CustomerId,
                o.OccasionType,
                o.PersonAssociated,
                o.OccasionDate,
                o.ReminderEnabled,
                MarketingConsent = c.Preference != null && c.Preference.MarketingConsent,
                c.FirstName,
                c.LastName,
                c.ContactNumber
            })
            .ToListAsync();

        var sent = await _db.Notifications
            .AsNoTracking()
            .Where(n => n.Status == "sent" && n.DedupeKey != null && n.DedupeKey.StartsWith("occ:"))
            .Select(n => new { n.DedupeKey, n.SentAt })
            .ToListAsync();

        var sentMap = sent
            .GroupBy(s => s.DedupeKey!)
            .ToDictionary(g => g.Key, g => g.Max(x => x.SentAt));

        var list = rows
            .Select(r =>
            {
                DateTime next = ReminderHelpers.NextOccurrence(r.OccasionDate, today);
                int daysAway = (next - today).Days;
                bool isSent = sentMap.TryGetValue($"occ:{r.CustomerOccasionId}:{next.Year}", out var sentAt);

                // Once this year's date has passed, "next" is next year's occurrence. Until its reminder
                // window starts, keep showing the reminder sent for this year's occasion. Occasions still
                // ahead this year never inherit last year's status, so they can be sent early.
                if (!isSent && next.Year > today.Year && daysAway > ReminderHelpers.ReminderWindowDays)
                    isSent = sentMap.TryGetValue($"occ:{r.CustomerOccasionId}:{today.Year}", out sentAt);

                string? blocked = ReminderHelpers.BlockedReason(r.ReminderEnabled, r.MarketingConsent);

                return new OccasionReminderDto
                {
                    CustomerOccasionId = r.CustomerOccasionId,
                    CustomerId = r.CustomerId,
                    CustomerName = $"{r.FirstName} {r.LastName}".Trim(),
                    ContactNumber = r.ContactNumber ?? string.Empty,
                    OccasionType = r.OccasionType,
                    PersonAssociated = r.PersonAssociated,
                    OccasionDate = r.OccasionDate,
                    NextDate = next,
                    DaysAway = daysAway,
                    ReminderEnabled = r.ReminderEnabled,
                    MarketingConsent = r.MarketingConsent,
                    CanSendReminder = blocked == null,
                    ReminderBlockedReason = blocked,
                    ReminderSent = isSent,
                    ReminderSentAt = isSent ? sentAt : null
                };
            })
            .OrderBy(o => o.DaysAway)
            .ThenBy(o => o.CustomerName)
            .ToList();

        return Ok(list);
    }

    // =============================================================
    // POST: api/occasions/5/reminder   (record that a reminder was sent; emailed too when possible)
    // =============================================================

    [HttpPost("{id:int}/reminder")]
    [RequireFeature(Feature.Actions)]   // viewing occasions is on every plan; sending reminders is not
    public async Task<ActionResult<NotificationDto>> SendReminder(
        int id,
        [FromBody] SendReminderRequest? request)
    {
        var occasion = await _db.CustomerOccasions
            .FirstOrDefaultAsync(o => o.CustomerOccasionId == id);

        if (occasion == null)
            return NotFound(new { message = "Occasion not found." });

        var customer = await _db.Customers
            .FirstOrDefaultAsync(c => c.CustomerId == occasion.CustomerId);

        if (customer == null)
            return NotFound(new { message = "Customer not found." });

        string name = $"{customer.FirstName} {customer.LastName}".Trim();

        if (!customer.IsActive)
            return BadRequest(new { message = $"{name} is inactive. Activate them first to send a reminder." });

        if (!occasion.ReminderEnabled)
            return BadRequest(new { message = $"Reminders are turned off for {name}'s {occasion.OccasionType.ToLowerInvariant()}. Turn on \"Remind\" in their profile to send one." });

        bool consent = await _db.CustomerPreferences
            .Where(p => p.CustomerId == customer.CustomerId)
            .Select(p => p.MarketingConsent)
            .FirstOrDefaultAsync();

        if (!consent)
            return BadRequest(new { message = $"{name} has not agreed to receive marketing messages." });

        DateTime today = ShopClock.Today;   // local (Manila) day
        DateTime next = ReminderHelpers.NextOccurrence(occasion.OccasionDate, today);
        string key = $"occ:{id}:{next.Year}";

        var existing = await _db.Notifications.FirstOrDefaultAsync(n => n.DedupeKey == key);

        if (existing != null && existing.Status == "sent")
            return Conflict(new { message = "A reminder was already sent for this occasion." });

        string message = (request?.Message ?? string.Empty).Trim();

        if (message.Length == 0)
            message = ReminderHelpers.DefaultMessage(name, occasion.PersonAssociated, occasion.OccasionType, next,
                await ShopName.OfAsync(_master, customer.TenantId));

        if (message.Length > 500)
            return BadRequest(new { message = "The message must be 500 characters or fewer." });

        if (existing == null)
        {
            string type = ReminderHelpers.NotificationType(occasion.OccasionType);
            int days = (next - today).Days;

            existing = new Notification
            {
                Type = type,
                Title = ReminderHelpers.NotificationTitle(type),
                CustomerId = customer.CustomerId,
                CustomerOccasionId = occasion.CustomerOccasionId,
                DedupeKey = key,
                CreatedAt = DateTime.UtcNow
            };

            existing.Message = ReminderHelpers.DescribeOccasion(
                name, occasion.PersonAssociated, occasion.OccasionType, next, days);

            _db.Notifications.Add(existing);
        }

        // The text that was sent is kept in the notification (history).
        existing.Message = message;
        existing.Status = "sent";
        existing.SentAt = DateTime.UtcNow;
        existing.IsRead = true;
        existing.SentByUserId = HttpContext.Items.TryGetValue(SessionAuthAttribute.UserIdKey, out var uid) && uid is int userId
            ? userId
            : null;

        await _db.SaveChangesAsync();

        // The customer agreed to marketing (checked above): email it too when they have an address and the
        // server can send email. The reminder is recorded either way, as before.
        string emailNote = string.Empty;

        if (_email.IsConfigured && customer.Email.Contains('@'))
        {
            string shopName = await ShopName.OfAsync(_master, customer.TenantId);

            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(45));

            var sent = (await _email.SendAsync(new[]
            {
                new EmailMessage(customer.Email, name, $"A reminder from {shopName}",
                    CampaignEmail.Body(message, customer.FirstName, shopName), shopName)
            }, cancellation: limit.Token))[0];

            emailNote = !sent.Sent ? $"The email to {customer.Email} could not be sent: {sent.Error}"
                : _email.RedirectAllTo.Length > 0 ? $"Emailed (redirected to {_email.RedirectAllTo}, demo mode)."
                : $"Emailed to {customer.Email}.";
        }

        await _audit.LogAsync(AuditActions.RemindersSent,
            $"Sent a {ReminderText.OccasionWord(occasion.OccasionType)} reminder to {name} ({next:MMM d})." +
            (emailNote.Length > 0 ? " " + emailNote : string.Empty),
            "Customer", customer.CustomerId);

        var dto = ReminderHelpers.ToDto(existing);
        dto.EmailNote = emailNote;
        return Ok(dto);
    }
}

/// <summary>Small helpers shared by the occasion and notification controllers.</summary>
internal static class ReminderHelpers
{
    /// <summary>How many days before an occasion its reminder becomes due (and shows in Notifications).</summary>
    public const int ReminderWindowDays = 14;

    /// <summary>
    /// Occasions a reminder may be sent for: "Remind" is on, and the customer is active and has agreed
    /// to marketing messages (the reminder text is promotional, like a campaign).
    /// </summary>
    public static IQueryable<int> RemindableOccasionIds(TenantDbContext db) =>
        db.CustomerOccasions
            .Where(o => o.ReminderEnabled &&
                        o.Customer != null && o.Customer.IsActive &&
                        o.Customer.Preference != null && o.Customer.Preference.MarketingConsent)
            .Select(o => o.CustomerOccasionId);

    /// <summary>Why no reminder can be sent (short, for the Occasions list), or null when one can.</summary>
    public static string? BlockedReason(bool reminderEnabled, bool marketingConsent) =>
        !reminderEnabled ? "Reminders off"
        : !marketingConsent ? "No consent"
        : null;

    /// <summary>Next time a yearly occasion happens, counting today.</summary>
    public static DateTime NextOccurrence(DateTime date, DateTime today)
    {
        int day = Math.Min(date.Day, DateTime.DaysInMonth(today.Year, date.Month));
        var next = new DateTime(today.Year, date.Month, day);

        if (next < today)
        {
            int year = today.Year + 1;
            day = Math.Min(date.Day, DateTime.DaysInMonth(year, date.Month));
            next = new DateTime(year, date.Month, day);
        }

        return next;
    }

    /// <summary>Notification types of occasion reminders (an occasion of type "Other" is an "Occasion").</summary>
    public static readonly string[] OccasionNotificationTypes = { "Birthday", "Anniversary", "Occasion" };

    public static string NotificationType(string occasionType)
    {
        if (string.Equals(occasionType, "Birthday", StringComparison.OrdinalIgnoreCase)) return "Birthday";
        if (string.Equals(occasionType, "Anniversary", StringComparison.OrdinalIgnoreCase)) return "Anniversary";
        return "Occasion";
    }

    /// <summary>"Upcoming Birthday", "Upcoming Anniversary", "Upcoming occasion".</summary>
    public static string NotificationTitle(string notificationType) =>
        notificationType == "Occasion" ? "Upcoming occasion" : $"Upcoming {notificationType}";

    public static string DaysText(int days) =>
        days <= 0 ? "today" : days == 1 ? "tomorrow" : $"{days} days away";

    public static string DescribeOccasion(
        string customerName, string? person, string occasionType, DateTime next, int days) =>
        ReminderText.Describe(customerName, person, occasionType, next, DaysText(days));

    public static string DefaultMessage(string customerName, string? person, string occasionType, DateTime next, string shopName) =>
        ReminderText.DefaultMessage(customerName, person, occasionType, next, shopName);

    public static NotificationDto ToDto(Notification n) => new()
    {
        NotificationId = n.NotificationId,
        Type = n.Type,
        Title = n.Title,
        Message = n.Message,
        Status = n.Status,
        CustomerId = n.CustomerId,
        CustomerOccasionId = n.CustomerOccasionId,
        IsRead = n.IsRead,
        CreatedAt = n.CreatedAt,
        SentAt = n.SentAt
    };
}
