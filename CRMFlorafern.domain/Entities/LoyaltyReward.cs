using System;

namespace CRMFlorafern.domain.Entities
{
    /// <summary>
    /// One redeemable reward in the Loyalty catalog (e.g. "Free Bud Vase - 50 pts").
    /// ClaimedCount is incremented when staff mark a reward as given to a customer.
    /// Place in: CRMFlorafern.domain/Entities/LoyaltyReward.cs
    /// </summary>
    public class LoyaltyReward : ITenantOwned
    {
        public int LoyaltyRewardId { get; set; }

        public int TenantId { get; set; }

        public string Name { get; set; } = string.Empty;

        public int PointsRequired { get; set; }

        public string Description { get; set; } = string.Empty;

        public bool IsActive { get; set; } = true;

        public int ClaimedCount { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
