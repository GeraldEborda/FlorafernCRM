using System;
using System.Collections.Generic;

namespace CRMFlorafern.domain.Entities;

/// <summary>
/// A marketing message to a group of customers (Actions feature: Small and Enterprise plans).
/// The app does not send it: staff send it themselves, then "Mark as Sent" records who it went to.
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

    /// <summary>Draft or Sent.</summary>
    public string Status { get; set; } = "Draft";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public int? CreatedByUserId { get; set; }

    public DateTime? SentAt { get; set; }
    public int? SentByUserId { get; set; }

    /// <summary>Filled in when marked as sent.</summary>
    public int RecipientCount { get; set; }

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

    public MarketingCampaign? Campaign { get; set; }

    public Customer? Customer { get; set; }
}
