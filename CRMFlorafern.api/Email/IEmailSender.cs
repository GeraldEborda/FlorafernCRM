namespace CRMFlorafern.api.Email;

/// <summary>One plain-text email to one customer, signed by a shop.</summary>
/// <param name="ToAddress">The customer's address (RedirectAllTo may replace it when sending).</param>
/// <param name="ShopName">The sender's display name ("Bloom Corner via Florafern CRM").</param>
public sealed record EmailMessage(string ToAddress, string ToName, string Subject, string Body, string ShopName);

/// <param name="Error">Null when the email was accepted by the mail server; otherwise why it was not.</param>
public sealed record EmailResult(EmailMessage Message, string? Error)
{
    public bool Sent => Error == null;
}

/// <summary>
/// Sends email for the shops (campaigns, occasion reminders). The implementation is SMTP (SmtpEmailSender,
/// settings in SmtpOptions). Sending never throws for one bad address: each message gets its own result.
/// </summary>
public interface IEmailSender
{
    /// <summary>False when the Smtp settings are missing: callers say so instead of trying to send.</summary>
    bool IsConfigured { get; }

    /// <summary>The demo address all mail goes to, or empty when customers are emailed for real.</summary>
    string RedirectAllTo { get; }

    /// <summary>
    /// Sends the messages one after the other over one connection. onResult runs after each message
    /// (to save progress). Messages not reached before cancellation are reported as failed.
    /// </summary>
    Task<List<EmailResult>> SendAsync(
        IReadOnlyList<EmailMessage> messages,
        Func<EmailResult, Task>? onResult = null,
        CancellationToken cancellation = default);
}

public static class EmailSenderMessages
{
    /// <summary>The one explanation shown wherever a send button is used without Smtp settings.</summary>
    public const string NotConfigured =
        "Email sending is not set up on the server yet. Ask the administrator to add the Smtp settings " +
        "(Host, Port, Username, Password, FromAddress) to the API's configuration, then try again.";
}
