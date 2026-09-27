using System;

namespace CRMFlorafern.domain.Entities;

/// <summary>
/// One recorded action: who did what, to which record, and when. Written by the API, never edited.
/// Owners read their own shop's entries; the Super Admin reads everything.
///
/// Not ITenantOwned on purpose: TenantId is null for events that belong to no shop (for example a
/// failed sign-in with an unknown username), so the table is filtered explicitly instead.
/// </summary>
public class AuditLog
{
    public long AuditLogId { get; set; }

    /// <summary>The shop the action concerns. Null = platform-wide.</summary>
    public int? TenantId { get; set; }

    public int? UserId { get; set; }

    /// <summary>Copied when written, so the entry still reads correctly if the account is renamed or removed.</summary>
    public string UserName { get; set; } = string.Empty;

    public string Role { get; set; } = string.Empty;

    /// <summary>e.g. "Login", "SaleCreated", "CustomerUpdated", "PlanChanged". See AuditActions.</summary>
    public string Action { get; set; } = string.Empty;

    /// <summary>e.g. "Customer", "Sale", "Subscription".</summary>
    public string? EntityType { get; set; }

    public int? EntityId { get; set; }

    /// <summary>Human-readable summary shown in the list.</summary>
    public string Details { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
