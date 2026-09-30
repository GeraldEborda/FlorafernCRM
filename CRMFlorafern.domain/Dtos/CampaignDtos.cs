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

    /// <summary>True when the app emailed it (Send Email), so SentCount / FailedCount and each recipient's result apply.</summary>
    public bool Emailed { get; set; }

    public int SentCount { get; set; }
    public int FailedCount { get; set; }
}

/// <summary>Campaign.Status values.</summary>
public static class CampaignStatus
{
    public const string Draft = "Draft";

    /// <summary>The emails are going out right now (the screen shows progress).</summary>
    public const string Sending = "Sending";

    public const string Sent = "Sent";
}

/// <summary>What happened to one recipient's email.</summary>
public static class DeliveryStatus
{
    public const string Pending = "Pending";
    public const string Sent = "Sent";
    public const string Failed = "Failed";
}

/// <summary>Whether the server can send email, for the Send Email button.</summary>
public class CampaignEmailSettingsDto
{
    /// <summary>False: the Smtp settings are missing on the server.</summary>
    public bool Configured { get; set; }

    /// <summary>Demo mode: every email goes to this address instead of the customers'. Empty = customers are emailed.</summary>
    public string RedirectAllTo { get; set; } = string.Empty;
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

    /// <summary>Emailed campaigns: Pending, Sent or Failed (DeliveryStatus). Empty otherwise.</summary>
    public string DeliveryStatus { get; set; } = string.Empty;

    /// <summary>Why the email failed.</summary>
    public string Error { get; set; } = string.Empty;
}
