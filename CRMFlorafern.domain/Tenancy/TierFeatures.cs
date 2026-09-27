using System.Collections.Generic;
using System.Linq;

using CRMFlorafern.domain.Enums;

namespace CRMFlorafern.domain.Tenancy;

/// <summary>
/// The single source of truth for which features each subscription tier includes.
/// Shared by the API (to block requests) and the WinForms app (to lock menu items).
///
///   Micro       Main Transaction, Data Collection
///   Small       + Business Intelligence, Actions
///   Enterprise  + Branching
/// </summary>
public static class TierFeatures
{
    private static readonly Feature[] MicroFeatures =
    {
        Feature.MainTransaction,
        Feature.DataCollection
    };

    private static readonly Feature[] SmallFeatures =
        MicroFeatures.Concat(new[] { Feature.BusinessIntelligence, Feature.Actions }).ToArray();

    private static readonly Feature[] EnterpriseFeatures =
        SmallFeatures.Append(Feature.Branching).ToArray();

    public static IReadOnlyList<Feature> For(SubscriptionTier tier) => tier switch
    {
        SubscriptionTier.Micro => MicroFeatures,
        SubscriptionTier.Small => SmallFeatures,
        SubscriptionTier.Enterprise => EnterpriseFeatures,
        _ => MicroFeatures
    };

    public static bool Has(SubscriptionTier tier, Feature feature) => For(tier).Contains(feature);

    /// <summary>List price per month in pesos; the Super Admin can set a different fee per shop.</summary>
    public static decimal DefaultMonthlyFee(SubscriptionTier tier) => tier switch
    {
        SubscriptionTier.Enterprise => 3999m,
        SubscriptionTier.Small => 1499m,
        _ => 499m
    };

    /// <summary>The cheapest tier that includes the feature, for "Available on the Small plan" messages.</summary>
    public static SubscriptionTier MinimumTierFor(Feature feature) =>
        new[] { SubscriptionTier.Micro, SubscriptionTier.Small, SubscriptionTier.Enterprise }
            .First(t => Has(t, feature));
}
