namespace CRMFlorafern.domain.Loyalty;

/// <summary>
/// Customer loyalty tiers by lifetime spend (total of all their purchases). Unlike the points
/// balance, lifetime spend never goes down, so a customer does not lose their tier by redeeming.
///
///   Bronze    under ₱5,000
///   Silver    ₱5,000 - ₱14,999
///   Gold      ₱15,000 - ₱39,999
///   Platinum  ₱40,000 and up
/// </summary>
public static class LoyaltyTiers
{
    public const string Bronze = "Bronze";
    public const string Silver = "Silver";
    public const string Gold = "Gold";
    public const string Platinum = "Platinum";

    public static readonly string[] All = { Bronze, Silver, Gold, Platinum };

    public static string Of(decimal lifetimeSpend) =>
        lifetimeSpend >= 40_000m ? Platinum
        : lifetimeSpend >= 15_000m ? Gold
        : lifetimeSpend >= 5_000m ? Silver
        : Bronze;

    /// <summary>Lifetime-spend range of a tier: Min inclusive, Max exclusive (null = no upper limit).</summary>
    public static (decimal Min, decimal? Max)? Range(string? tier) => tier switch
    {
        Bronze => (0m, 5_000m),
        Silver => (5_000m, 15_000m),
        Gold => (15_000m, 40_000m),
        Platinum => (40_000m, null),
        _ => null
    };
}
