using System;

namespace CRMFlorafern.domain.Entities
{
    /// <summary>
    /// One loyalty reward claimed by a customer (points spent outside a sale).
    /// Kept as history so Point History and "Points Redeemed" include reward claims.
    /// Place in: CRMFlorafern.domain/Entities/RewardRedemption.cs
    /// </summary>
    public class RewardRedemption : ITenantOwned
    {
        public int RewardRedemptionId { get; set; }

        public int TenantId { get; set; }

        public int CustomerId { get; set; }

        public int LoyaltyRewardId { get; set; }

        /// <summary>The reward's name when it was claimed, so renaming the reward later keeps history as it was.</summary>
        public string RewardName { get; set; } = string.Empty;

        public int PointsSpent { get; set; }

        public int BalanceBefore { get; set; }

        public int BalanceAfter { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public int? RecordedByUserId { get; set; }

        public Customer? Customer { get; set; }

        public LoyaltyReward? LoyaltyReward { get; set; }
    }
}
