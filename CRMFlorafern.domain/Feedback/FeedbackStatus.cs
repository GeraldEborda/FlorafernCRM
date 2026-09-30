namespace CRMFlorafern.domain.Feedback;

/// <summary>
/// Statuses of a Feedback &amp; Inquiries entry, shared by the API and the app.
///
/// Inquiries and complaints go Open → In Progress → Resolved (with a resolution note). A "Feedback" entry
/// (praise, a suggestion) is not a problem to resolve: it is only Open or Acknowledged, and the reply is
/// optional. It is still stored as "Resolved"; Acknowledged is only how it is shown.
/// </summary>
public static class FeedbackStatus
{
    public const string Open = "Open";
    public const string InProgress = "In Progress";
    public const string Resolved = "Resolved";

    /// <summary>Display name of a resolved "Feedback" entry (stored as Resolved).</summary>
    public const string Acknowledged = "Acknowledged";

    public const string FeedbackType = "Feedback";

    public static bool IsFeedback(string? type) => type == FeedbackType;

    /// <summary>The status as shown to users: Acknowledged instead of Resolved for Feedback entries.</summary>
    public static string Display(string? type, string? status) =>
        status == Resolved && IsFeedback(type) ? Acknowledged : status ?? string.Empty;

    /// <summary>The statuses users can choose for an entry of this type, in display form.</summary>
    public static string[] ChoicesFor(string? type) =>
        IsFeedback(type) ? new[] { Open, Acknowledged } : new[] { Open, InProgress, Resolved };

    /// <summary>A displayed (or stored) status back to the stored value; null when not a valid status.</summary>
    public static string? ToStored(string? status) => (status ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "open" => Open,
        "in progress" => InProgress,
        "resolved" or "acknowledged" => Resolved,
        _ => null
    };

    /// <summary>Inquiries and complaints need a note to be resolved; the reply to feedback is optional.</summary>
    public static bool NoteRequired(string? type) => !IsFeedback(type);
}
