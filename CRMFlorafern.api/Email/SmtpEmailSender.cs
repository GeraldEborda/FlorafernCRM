using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace CRMFlorafern.api.Email;

/// <summary>
/// IEmailSender over SMTP, using MailKit (System.Net.Mail's SmtpClient is no longer recommended by
/// Microsoft, and cannot do TLS-from-the-start on port 465).
/// </summary>
public class SmtpEmailSender : IEmailSender
{
    /// <summary>How long one connect, sign-in or send may take before it counts as failed.</summary>
    private static readonly TimeSpan StepTimeout = TimeSpan.FromSeconds(30);

    private readonly SmtpOptions _options;
    private readonly ILogger<SmtpEmailSender> _logger;

    public SmtpEmailSender(IOptions<SmtpOptions> options, ILogger<SmtpEmailSender> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public bool IsConfigured => _options.IsConfigured;

    public string RedirectAllTo => (_options.RedirectAllTo ?? string.Empty).Trim();

    public async Task<List<EmailResult>> SendAsync(
        IReadOnlyList<EmailMessage> messages,
        Func<EmailResult, Task>? onResult = null,
        CancellationToken cancellation = default)
    {
        var results = new List<EmailResult>(messages.Count);

        using var client = new SmtpClient { Timeout = (int)StepTimeout.TotalMilliseconds };
        string? connectionError = null;

        foreach (var message in messages)
        {
            string? error;

            if (!IsConfigured)
            {
                error = EmailSenderMessages.NotConfigured;
            }
            else if (cancellation.IsCancellationRequested)
            {
                error = "Not sent: sending was stopped because it took too long.";
            }
            else
            {
                try
                {
                    // (Re)connect when needed: the first message, or after the server dropped the connection.
                    if (!client.IsConnected)
                        connectionError = await ConnectAsync(client, cancellation);

                    if (connectionError != null)
                    {
                        error = connectionError;
                    }
                    else
                    {
                        using var step = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
                        step.CancelAfter(StepTimeout);

                        await client.SendAsync(Build(message), step.Token);
                        error = null;
                    }
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    // One refused address must not stop the rest.
                    error = Describe(ex);
                    _logger.LogWarning(ex, "Email to {Address} was not sent", message.ToAddress);
                }
            }

            var result = new EmailResult(message, error);
            results.Add(result);

            if (onResult != null)
                await onResult(result);
        }

        if (client.IsConnected)
        {
            try { await client.DisconnectAsync(true, CancellationToken.None); }
            catch (Exception ex) { _logger.LogDebug(ex, "SMTP disconnect failed"); }
        }

        return results;
    }

    /// <summary>Connects and signs in. Returns why it failed (the same reason then applies to every message), or null.</summary>
    private async Task<string?> ConnectAsync(SmtpClient client, CancellationToken cancellation)
    {
        try
        {
            using var step = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            step.CancelAfter(StepTimeout);

            var security = !_options.EnableSsl ? SecureSocketOptions.None
                : _options.Port == 465 ? SecureSocketOptions.SslOnConnect
                : SecureSocketOptions.StartTls;

            await client.ConnectAsync(_options.Host.Trim(), _options.Port, security, step.Token);

            if (!string.IsNullOrWhiteSpace(_options.Username))
                await client.AuthenticateAsync(_options.Username.Trim(), _options.Password, step.Token);

            return null;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Could not connect or sign in to the SMTP server {Host}:{Port}", _options.Host, _options.Port);

            if (client.IsConnected)
            {
                try { await client.DisconnectAsync(true, CancellationToken.None); }
                catch { /* already broken */ }
            }

            return ex is AuthenticationException
                ? "The mail server refused the sign-in. Check the Smtp Username and Password (for Gmail: an App Password)."
                : $"Could not reach the mail server ({Describe(ex)}).";
        }
    }

    private MimeMessage Build(EmailMessage message)
    {
        string fromName = string.IsNullOrWhiteSpace(_options.FromName)
            ? message.ShopName
            : $"{message.ShopName} via {_options.FromName.Trim()}";

        var mime = new MimeMessage();
        mime.From.Add(new MailboxAddress(fromName, _options.FromAddress.Trim()));
        mime.Subject = message.Subject;

        // The id is built from the sender's domain (the default would put this computer's name in every email).
        string from = _options.FromAddress.Trim();
        mime.MessageId = MimeKit.Utils.MimeUtils.GenerateMessageId(from[(from.IndexOf('@') + 1)..]);

        string body = message.Body;

        if (RedirectAllTo.Length > 0)
        {
            // Demo mode: one inbox gets everything, and each email says who it was really for.
            mime.To.Add(new MailboxAddress(message.ToName, RedirectAllTo));
            body = $"[Demo mode - this email was meant for {message.ToName} <{message.ToAddress}> and was redirected to you.]\n\n" + body;
        }
        else
        {
            mime.To.Add(new MailboxAddress(message.ToName, message.ToAddress.Trim()));
        }

        mime.Body = new TextPart("plain") { Text = body };
        return mime;
    }

    private static string Describe(Exception ex) => ex switch
    {
        OperationCanceledException => "the mail server took too long to answer",
        SmtpCommandException smtp => $"the mail server refused it: {smtp.Message}",
        ParseException => "the email address is not valid",
        _ => ex.Message
    };
}
