using System;
using System.Collections.Generic;
using CRMFlorafern.domain.Enums;

namespace CRMFlorafern.Session;

public class SessionContext
{
    public int UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public string Token { get; set; } = string.Empty;

    // ---- The user's shop (all empty for the SuperAdmin) ----

    public int? TenantId { get; set; }
    public string TenantName { get; set; } = string.Empty;
    public SubscriptionTier? Tier { get; set; }

    /// <summary>The branch the user works at (their own branch, otherwise the shop's main branch).</summary>
    public int? BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;

    /// <summary>True when the user may only see their own branch's data.</summary>
    public bool IsBranchRestricted { get; set; }

    /// <summary>
    /// The branch picked in the header (Enterprise Owner/Manager): Dashboard, Sales, BI and Reports show
    /// only this branch, and new sales are recorded there. Null = all branches.
    /// </summary>
    public int? ViewBranchId { get; set; }

    /// <summary>Name of ViewBranchId, or empty when all branches are shown.</summary>
    public string ViewBranchName { get; set; } = string.Empty;

    /// <summary>Where a new sale will be recorded: the picked branch, otherwise the user's own branch.</summary>
    public string SaleBranchName => ViewBranchId != null ? ViewBranchName : BranchName;

    /// <summary>Owners and Managers of an Enterprise shop who are not tied to one branch can switch branches.</summary>
    public bool CanChooseBranch => Has(Feature.Branching) && !IsBranchRestricted && (IsOwner || IsManager);

    /// <summary>What the shop's plan includes (sent by the API at sign-in).</summary>
    public HashSet<Feature> Features { get; set; } = new();

    /// <summary>The account still has its seeded password; Program.cs asks for a new one before MainForm.</summary>
    public bool MustChangePassword { get; set; }

    public bool IsSuperAdmin => Role == "SuperAdmin";
    public bool IsOwner => Role == "Owner";
    public bool IsManager => Role == "Manager";
    public bool IsFlorist => Role == "Florist";

    /// <summary>Owner and Manager can edit customers and (de)activate them. Florists cannot.</summary>
    public bool CanManageCustomers => IsOwner || IsManager;

    /// <summary>True when the shop's plan includes the feature. Always false for the SuperAdmin.</summary>
    public bool Has(Feature feature) => Features.Contains(feature);

    /// <summary>
    /// The plan feature a sidebar module needs, or null when every plan has it.
    /// Keep in line with the [RequireFeature] attributes on the API controllers.
    /// </summary>
    public static Feature? FeatureForModule(string moduleLabel) => moduleLabel switch
    {
        "Business Intelligence" => Feature.BusinessIntelligence,
        "Reports" => Feature.BusinessIntelligence,
        "Loyalty & Rewards" => Feature.Actions,
        "Marketing Campaigns" => Feature.Actions,
        "Branches" => Feature.Branching,
        _ => null
    };

    /// <summary>
    /// True when the module is part of a shop plan this shop does not have. MainForm leaves these
    /// modules out of the sidebar.
    /// </summary>
    public bool IsModuleLocked(string moduleLabel) =>
        !IsSuperAdmin && FeatureForModule(moduleLabel) is Feature f && !Has(f);

    /// <summary>Reads the feature names sent by the API ("MainTransaction", ...), ignoring unknown ones.</summary>
    public static HashSet<Feature> ParseFeatures(IEnumerable<string>? names)
    {
        var set = new HashSet<Feature>();

        foreach (string name in names ?? Array.Empty<string>())
        {
            if (Enum.TryParse(name, out Feature f))
                set.Add(f);
        }

        return set;
    }
}
