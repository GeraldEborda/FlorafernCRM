namespace CRMFlorafern.api.Email;

/// <summary>
/// Outgoing email settings, from the "Smtp" configuration section. The password must never be in
/// appsettings.json: set it with user-secrets (development) or an environment variable (Smtp__Password).
///
///   dotnet user-secrets set "Smtp:Host" "smtp.gmail.com" --project CRMFlorafern.api
///
/// Without Host and FromAddress, email sending is "not configured" and the send actions say so.
/// </summary>
public class SmtpOptions
{
    public const string Section = "Smtp";

    public string Host { get; set; } = string.Empty;

    /// <summary>587 (STARTTLS) for Gmail and most providers; 465 is TLS from the first byte.</summary>
    public int Port { get; set; } = 587;

    /// <summary>True: the connection must be encrypted (STARTTLS, or TLS on port 465). False: no encryption (a local test server).</summary>
    public bool EnableSsl { get; set; } = true;

    /// <summary>Leave empty for a server that needs no sign-in.</summary>
    public string Username { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;

    public string FromAddress { get; set; } = string.Empty;

    /// <summary>Shown after the shop's name: "Bloom Corner via Florafern CRM".</summary>
    public string FromName { get; set; } = string.Empty;

    /// <summary>
    /// Demo / testing: when set, EVERY email goes to this one address instead of the customer's, and the
    /// email starts with a line naming who it was meant for. Leave empty to email customers for real.
    /// </summary>
    public string RedirectAllTo { get; set; } = string.Empty;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(Host) && !string.IsNullOrWhiteSpace(FromAddress);
}
