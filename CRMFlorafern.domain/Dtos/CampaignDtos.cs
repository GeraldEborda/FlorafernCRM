using System;

namespace CRMFlorafern.domain.Dtos;

// Marketing Campaigns (Actions feature: Small and Enterprise plans).

public class CampaignDto
{
    public int CampaignId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string Channel { get; set; } = string.Empty;
    public string Audience { get; set; } = string.Empty;
    public string AudienceLabel { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;

    /// <summary>Draft: how many customers it would reach now. Sent: how many it went to.</summary>
    public int RecipientCount { get; set; }

    public DateTime CreatedAt { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime? SentAt { get; set; }
    public string SentBy { get; set; } = string.Empty;
}

public class SaveCampaignRequest
{
    public string Name { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string Channel { get; set; } = "SMS";
    public string Audience { get; set; } = "All";
}

/// <summary>One audience the user can pick, with how many consenting customers it has right now.</summary>
public class CampaignAudienceDto
{
    public string Key { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int SmsCount { get; set; }
    public int EmailCount { get; set; }
    public int FacebookCount { get; set; }
}

public class CampaignRecipientDto
{
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string ContactNumber { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;

    /// <summary>The message with {FirstName} and {ShopName} filled in for this customer.</summary>
    public string PersonalizedMessage { get; set; } = string.Empty;
}
