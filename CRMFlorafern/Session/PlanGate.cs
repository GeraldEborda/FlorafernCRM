using System.Windows.Forms;
using CRMFlorafern.domain.Enums;
using CRMFlorafern.domain.Tenancy;

namespace CRMFlorafern.Session;

/// <summary>
/// Checks a button's action against the shop's plan before calling the API, and explains
/// what to do when it is not included. The API blocks these calls too; this just says so nicely.
///
///   if (!PlanGate.Allow(this, _session, Feature.Actions, "Sending reminders")) return;
/// </summary>
public static class PlanGate
{
    public static bool Allow(IWin32Window owner, SessionContext session, Feature feature, string what)
    {
        if (session.Has(feature))
            return true;

        MessageBox.Show(owner, UpgradeMessage(session, feature, what), "Not included in your plan",
            MessageBoxButtons.OK, MessageBoxIcon.Information);

        return false;
    }

    public static string UpgradeMessage(SessionContext session, Feature feature, string what)
    {
        var needed = TierFeatures.MinimumTierFor(feature);
        string current = session.Tier?.ToString() ?? "current";

        return $"{what} is available on the {needed} plan and above.\n\n" +
               $"{(string.IsNullOrEmpty(session.TenantName) ? "Your shop" : session.TenantName)} is on the {current} plan. " +
               "Please contact Florafern to upgrade.";
    }
}
