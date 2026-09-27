using System;

namespace CRMFlorafern.domain.Entities
{
    /// <summary>
    /// One notification in the Notifications screen: an upcoming birthday / anniversary,
    /// an overdue balance, or a system message. Reminders that were sent are kept here as history.
    /// Place in: CRMFlorafern.domain/Entities/Notification.cs
    /// </summary>
    public class Notification : ITenantOwned
    {
        public int NotificationId { get; set; }

        public int TenantId { get; set; }

        /// <summary>Birthday, Anniversary, Balance, Loyalty or System.</summary>
        public string Type { get; set; } = "System";

        public string Title { get; set; } = string.Empty;

        public string Message { get; set; } = string.Empty;

        public int? CustomerId { get; set; }

        public int? CustomerOccasionId { get; set; }

        /// <summary>pending = needs action, sent = reminder was sent.</summary>
        public string Status { get; set; } = "pending";

        public bool IsRead { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? SentAt { get; set; }

        public int? SentByUserId { get; set; }

        /// <summary>
        /// Prevents duplicates, for example "occ:12:2026" (occasion 12, year 2026)
        /// or "bal:7:202609" (overdue balance of customer 7, September 2026).
        /// </summary>
        public string? DedupeKey { get; set; }
    }
}
