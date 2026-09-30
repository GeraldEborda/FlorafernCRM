using System;
using System.Collections.Generic;

namespace CRMFlorafern.domain.Entities;

/// <summary>
/// A marketing message to a group of customers (Actions feature: Small and Enterprise plans).
/// Email campaigns are sent by the app ("Send Email"), with a result per recipient. SMS and Facebook are
/// sent by staff themselves, then "Mark as Sent" records who it went to.
/// Only customers who gave marketing consent are ever included.
/// </summary>
public class MarketingCampaign : ITenantOwned
{
    public int CampaignId { get; set; }

    public int TenantId { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>May contain {FirstName} and {ShopName} (MessageTemplate), replaced per customer when previewed.</summary>
    public string Message { get; set; } = string.Empty;

    /// <summary>SMS, Email or Facebook.</summary>
    public string Channel { get; set; } = "SMS";

    /// <summary>"All", "Birthdays" (this month) or a customer segment name, e.g. "At Risk".</summary>
    public string Audience { get; set; } = "All";

    /// <summary>Draft, Sending (emails are going out now) or Sent. See CampaignStatus.</summary>
    public string Status { get; set; } = "Draft";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public int? CreatedByUserId { get; set; }

    public DateTime? SentAt { get; set; }
    public int? SentByUserId { get; set; }

    /// <summary>Filled in when marked as sent, or when Send Email starts.</summary>
    public int RecipientCount { get; set; }

    /// <summary>Email campaigns sent by the app: how many recipients the mail server accepted.</summary>
    public int SentCount { get; set; }

    /// <summary>Email campaigns sent by the app: how many could not be sent (see each recipient's Error).</summary>
    public int FailedCount { get; set; }

    /// <summary>Who the campaign went to, frozen when it was marked as sent.</summary>
    public ICollection<CampaignRecipient> Recipients { get; set; } = new List<CampaignRecipient>();
}

/// <summary>One customer a sent campaign went to.</summary>
public class CampaignRecipient : ITenantOwned
{
    public int CampaignRecipientId { get; set; }

    public int TenantId { get; set; }

    public int CampaignId { get; set; }

    public int CustomerId { get; set; }

    /// <summary>The address the email was sent to (kept as it was at that moment). Null for SMS / Facebook.</summary>
    public string? Email { get; set; }

    /// <summary>Pending, Sent or Failed (DeliveryStatus) for emails sent by the app; null when recorded with "Mark as Sent".</summary>
    public string? DeliveryStatus { get; set; }

    /// <summary>Why it failed.</summary>
    public string? Error { get; set; }

    public DateTime? SentAt { get; set; }

    public MarketingCampaign? Campaign { get; set; }

    public Customer? Customer { get; set; }
}
