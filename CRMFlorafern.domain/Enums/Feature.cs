namespace CRMFlorafern.domain.Enums;

/// <summary>
/// Features a shop's subscription tier can unlock. Checked by the API (RequireFeature) and the
/// WinForms menu. Super Admin screens are gated by the SuperAdmin role instead, not by a tier.
/// </summary>
public enum Feature
{
    /// <summary>Sales, new sale, credit and balances, products.</summary>
    MainTransaction = 1,

    /// <summary>Customers and their preferences, occasions, feedback and inquiries.</summary>
    DataCollection = 2,

    /// <summary>Business Intelligence analytics and reports.</summary>
    BusinessIntelligence = 3,

    /// <summary>Retention actions, reminders, notifications, loyalty and campaigns.</summary>
    Actions = 4,

    /// <summary>More than one branch: branch management and per-branch sales and reports.</summary>
    Branching = 5
}
