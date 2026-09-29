namespace CRMFlorafern.api.Security;

/// <summary>
/// The current Terms &amp; Conditions version. Every signed-in user (the Super Admin too, as the app does)
/// must have agreed to it before the API serves them, except the endpoints marked [AllowWithoutTerms].
/// Keep in sync with TermsForm's display; bump the version whenever the wording changes.
/// </summary>
public static class TermsOfUse
{
    public const string CurrentVersion = "1.2";
    public const string EffectiveDate = "October 1, 2025";

    public const string NotAcceptedMessage = "Please accept the terms of use first.";
}

/// <summary>
/// The endpoint works before the user has accepted the current terms: reading and accepting them, and
/// the forced password change that comes first for a new account. (Sign-in, sign-out and api/auth/me do
/// not use SessionAuth, so they are never blocked.)
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class AllowWithoutTermsAttribute : Attribute
{
}
