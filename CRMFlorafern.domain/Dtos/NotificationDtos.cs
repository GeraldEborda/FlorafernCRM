using System;
using System.Text.Json.Serialization;

namespace CRMFlorafern.domain.Dtos;


/// <summary>One birthday / anniversary in the Occasions &amp; Reminders screen.</summary>
public class OccasionReminderDto
{
    public int CustomerOccasionId { get; set; }
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string ContactNumber { get; set; } = string.Empty;
    public string OccasionType { get; set; } = string.Empty;
    public string? PersonAssociated { get; set; }

    /// <summary>The date stored for the occasion (it repeats every year).</summary>
    public DateTime OccasionDate { get; set; }

    /// <summary>The next time it happens, from today on.</summary>
    public DateTime NextDate { get; set; }

    public int DaysAway { get; set; }
    public bool ReminderEnabled { get; set; }

    /// <summary>The customer agreed to marketing messages (reminders are promotional).</summary>
    public bool MarketingConsent { get; set; }

    /// <summary>True when "Remind" is on and the customer has given consent.</summary>
    public bool CanSendReminder { get; set; }

    /// <summary>"Reminders off" or "No consent" when no reminder can be sent; otherwise null.</summary>
    public string? ReminderBlockedReason { get; set; }

    public bool ReminderSent { get; set; }
    public DateTime? ReminderSentAt { get; set; }

    [JsonIgnore]
    public bool IsAnniversary =>
        string.Equals(OccasionType, "Anniversary", StringComparison.OrdinalIgnoreCase);
}

public class SendReminderRequest
{
    public string? Message { get; set; }
}

public class NotificationDto
{
    public int NotificationId { get; set; }
    public string Type { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int? CustomerId { get; set; }
    public int? CustomerOccasionId { get; set; }
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? SentAt { get; set; }

    /// <summary>
    /// Only in the answer to "send reminder": what happened to the email ("Emailed to ...", or why it
    /// failed). Empty when no email was attempted (no address, or email is not set up on the server).
    /// </summary>
    public string EmailNote { get; set; } = string.Empty;
}
