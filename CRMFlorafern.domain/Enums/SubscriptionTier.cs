namespace CRMFlorafern.domain.Enums;

/// <summary>
/// The plan a shop (tenant) is subscribed to. Each tier includes everything in the tier below it.
/// See TierFeatures for exactly which features each tier unlocks.
/// </summary>
public enum SubscriptionTier
{
    Micro = 1,
    Small = 2,
    Enterprise = 3
}
