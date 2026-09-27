using System;

namespace CRMFlorafern.domain.Entities
{
    /// <summary>
    /// One inquiry, complaint, or feedback entry. Works for existing customers (CustomerId set)
    /// and walk-ins / callers who are not yet customers (CustomerId null, contact info kept as text).
    /// Place in: CRMFlorafern.domain/Entities/CustomerFeedback.cs
    /// </summary>
    public class CustomerFeedback : ITenantOwned
    {
        public int FeedbackId { get; set; }

        public int TenantId { get; set; }

        /// <summary>Inquiry, Complaint, or Feedback.</summary>
        public string Type { get; set; } = "Inquiry";

        public string Subject { get; set; } = string.Empty;

        public string Message { get; set; } = string.Empty;

        public string ContactName { get; set; } = string.Empty;

        public string? ContactNumber { get; set; }

        /// <summary>Optional link to an existing customer record.</summary>
        public int? CustomerId { get; set; }

        /// <summary>Open, In Progress, or Resolved.</summary>
        public string Status { get; set; } = "Open";

        public string? Resolution { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public int? CreatedByUserId { get; set; }

        public DateTime? ResolvedAt { get; set; }

        public int? ResolvedByUserId { get; set; }

        public Customer? Customer { get; set; }
    }
}
