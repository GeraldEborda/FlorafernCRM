using CRMFlorafern.api.Auditing;
using CRMFlorafern.api.Security;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.domain.Entities;
using CRMFlorafern.domain.Enums;
using CRMFlorafern.domain.Feedback;
using CRMFlorafern.infrastructure.data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRMFlorafern.api.Controllers;

/// <summary>
/// Feedback &amp; Inquiries: Inquiry, Complaint, or Feedback entries.
/// Florists can create and view; only Owner and Manager can resolve or change status.
/// Inquiries and complaints: Open ↔ In Progress → Resolved (note required). Feedback: Open → Acknowledged
/// (stored as Resolved, reply optional). Resolved / acknowledged entries are read-only (FeedbackStatus).
/// </summary>
[ApiController]
[Route("api/feedback")]
[SessionAuth(UserRole.Owner, UserRole.Manager, UserRole.Florist)]
public class FeedbackController : ControllerBase
{
    private static readonly string[] Types = { "Inquiry", "Complaint", FeedbackStatus.FeedbackType };

    private readonly TenantDbContext _db;
    private readonly MasterDbContext _master;   // accounts and the shop's name (master database)
    private readonly AuditLogger _audit;

    public FeedbackController(TenantDbContext db, MasterDbContext master, AuditLogger audit)
    {
        _db = db;
        _master = master;
        _audit = audit;
    }

    // =============================================================
    // GET: api/feedback
    // =============================================================

    [HttpGet]
    public async Task<ActionResult<FeedbackSummaryDto>> GetAll()
    {
        var rows = await _db.CustomerFeedbacks
            .AsNoTracking()
            .OrderByDescending(f => f.CreatedAt)
            .Take(500)
            .ToListAsync();

        var userIds = rows
            .SelectMany(r => new[] { r.CreatedByUserId, r.ResolvedByUserId })
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();

        var names = (await _master.Users
                .AsNoTracking()
                .Where(u => userIds.Contains(u.UserId))
                .Select(u => new { u.UserId, u.FirstName, u.LastName })
                .ToListAsync())
            .ToDictionary(u => u.UserId, u => $"{u.FirstName} {u.LastName}".Trim());

        string NameOf(int? id) => id.HasValue && names.TryGetValue(id.Value, out var n) ? n : string.Empty;

        var items = rows.Select(r => new FeedbackListItemDto
        {
            FeedbackId = r.FeedbackId,
            Type = r.Type,
            Subject = r.Subject,
            Message = r.Message,
            ContactName = r.ContactName,
            ContactNumber = r.ContactNumber ?? string.Empty,
            CustomerId = r.CustomerId,
            Status = r.Status,
            Resolution = r.Resolution,
            CreatedAt = r.CreatedAt,
            CreatedByName = NameOf(r.CreatedByUserId),
            ResolvedAt = r.ResolvedAt,
            ResolvedByName = r.ResolvedByUserId.HasValue ? NameOf(r.ResolvedByUserId) : null
        }).ToList();

        return Ok(new FeedbackSummaryDto
        {
            Open = items.Count(i => i.Status == "Open"),
            InProgress = items.Count(i => i.Status == "In Progress"),
            Resolved = items.Count(i => i.Status == "Resolved"),
            Total = items.Count,
            Complaints = items.Count(i => i.Type == "Complaint" && i.Status != "Resolved"),
            Items = items
        });
    }

    // =============================================================
    // POST: api/feedback
    // =============================================================

    [HttpPost]
    public async Task<ActionResult<FeedbackListItemDto>> Create([FromBody] CreateFeedbackRequest request)
    {
        string? error = Validate(request, out string type, out string subject, out string message,
            out string contactName, out string? contactNumber);

        if (error != null)
            return BadRequest(new { message = error });

        if (request.CustomerId.HasValue)
        {
            bool exists = await _db.Customers.AnyAsync(c => c.CustomerId == request.CustomerId.Value);
            if (!exists)
                return BadRequest(new { message = "The selected customer was not found." });
        }

        var entry = new CustomerFeedback
        {
            Type = type,
            Subject = subject,
            Message = message,
            ContactName = contactName,
            ContactNumber = contactNumber,
            CustomerId = request.CustomerId,
            Status = "Open",
            CreatedAt = DateTime.UtcNow,
            CreatedByUserId = CurrentUserId()
        };

        _db.CustomerFeedbacks.Add(entry);
        await _db.SaveChangesAsync();

        return Ok(new FeedbackListItemDto
        {
            FeedbackId = entry.FeedbackId,
            Type = entry.Type,
            Subject = entry.Subject,
            Message = entry.Message,
            ContactName = entry.ContactName,
            ContactNumber = entry.ContactNumber ?? string.Empty,
            CustomerId = entry.CustomerId,
            Status = entry.Status,
            CreatedAt = entry.CreatedAt
        });
    }

    // =============================================================
    // PUT: api/feedback/5/status
    // =============================================================

    [HttpPut("{id:int}/status")]
    [SessionAuth(UserRole.Owner, UserRole.Manager)]
    public async Task<IActionResult> UpdateStatus(int id, [FromBody] UpdateFeedbackStatusRequest request)
    {
        var entry = await _db.CustomerFeedbacks.FirstOrDefaultAsync(f => f.FeedbackId == id);

        if (entry == null)
            return NotFound(new { message = "Entry not found." });

        bool isFeedback = FeedbackStatus.IsFeedback(entry.Type);

        // A resolved (or acknowledged) entry is a closed record: it can be viewed, not changed.
        if (entry.Status == FeedbackStatus.Resolved)
        {
            return BadRequest(new
            {
                message = $"This entry was already {FeedbackStatus.Display(entry.Type, entry.Status).ToLowerInvariant()} and can no longer be changed."
            });
        }

        // "Acknowledged" is accepted as the name of Resolved for feedback; it is stored as Resolved.
        string? match = FeedbackStatus.ToStored(request.Status);

        // ...but only for feedback: an inquiry or complaint is resolved, not acknowledged.
        if (!isFeedback && string.Equals((request.Status ?? string.Empty).Trim(), FeedbackStatus.Acknowledged,
                StringComparison.OrdinalIgnoreCase))
            match = null;

        if (match == null)
        {
            return BadRequest(new
            {
                message = isFeedback
                    ? "Status must be Open or Acknowledged."
                    : "Status must be Open, In Progress, or Resolved."
            });
        }

        // Feedback is not worked on like a problem: it is only open or acknowledged.
        if (isFeedback && match == FeedbackStatus.InProgress)
            return BadRequest(new { message = "Feedback is either open or acknowledged; it has no In Progress step." });

        string? resolution = string.IsNullOrWhiteSpace(request.Resolution) ? null : request.Resolution!.Trim();

        if (match == FeedbackStatus.Resolved && resolution == null && FeedbackStatus.NoteRequired(entry.Type))
            return BadRequest(new { message = "Please add a short resolution note before marking this as resolved." });

        if (resolution != null && resolution.Length > 1000)
            return BadRequest(new { message = "The resolution note must be 1000 characters or fewer." });

        bool resolvedNow = match == FeedbackStatus.Resolved;

        entry.Status = match;
        entry.Resolution = resolution ?? entry.Resolution;

        if (match == FeedbackStatus.Resolved)
        {
            entry.ResolvedAt = DateTime.UtcNow;
            entry.ResolvedByUserId = CurrentUserId();
        }
        else
        {
            entry.ResolvedAt = null;
            entry.ResolvedByUserId = null;
        }

        await _db.SaveChangesAsync();

        if (resolvedNow)
        {
            string details = isFeedback
                ? $"Acknowledged feedback \"{entry.Subject}\" from {entry.ContactName}" +
                  (string.IsNullOrEmpty(entry.Resolution) ? "." : $": {entry.Resolution}")
                : $"Resolved {entry.Type.ToLowerInvariant()} \"{entry.Subject}\" from {entry.ContactName}: {entry.Resolution}";

            await _audit.LogAsync(AuditActions.FeedbackResolved, details, "Feedback", entry.FeedbackId);
        }

        return NoContent();
    }

    // =============================================================
    // helpers
    // =============================================================

    private int? CurrentUserId() =>
        HttpContext.Items.TryGetValue(SessionAuthAttribute.UserIdKey, out var uid) && uid is int id ? id : null;

    private static string? Validate(
        CreateFeedbackRequest? r,
        out string type, out string subject, out string message,
        out string contactName, out string? contactNumber)
    {
        type = "Inquiry";
        subject = string.Empty;
        message = string.Empty;
        contactName = string.Empty;
        contactNumber = null;

        if (r == null)
            return "Feedback information is required.";

        string t = (r.Type ?? string.Empty).Trim();
        string? matchType = Types.FirstOrDefault(x => x.Equals(t, StringComparison.OrdinalIgnoreCase));

        if (matchType == null)
            return "Type must be Inquiry, Complaint, or Feedback.";

        string s = (r.Subject ?? string.Empty).Trim();
        if (s.Length == 0) return "Subject is required.";
        if (s.Length > 150) return "Subject must be 150 characters or fewer.";

        string m = (r.Message ?? string.Empty).Trim();
        if (m.Length == 0) return "Message is required.";
        if (m.Length > 1000) return "Message must be 1000 characters or fewer.";

        string name = (r.ContactName ?? string.Empty).Trim();
        if (name.Length == 0) return "Contact name is required.";
        if (name.Length > 150) return "Contact name must be 150 characters or fewer.";

        string? number = string.IsNullOrWhiteSpace(r.ContactNumber) ? null : r.ContactNumber!.Trim();
        if (number != null && number.Length > 30) return "Contact number must be 30 characters or fewer.";

        type = matchType;
        subject = s;
        message = m;
        contactName = name;
        contactNumber = number;

        return null;
    }
}
