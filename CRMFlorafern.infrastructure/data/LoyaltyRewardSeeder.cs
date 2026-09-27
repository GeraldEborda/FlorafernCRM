using System.Threading.Tasks;
using CRMFlorafern.domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CRMFlorafern.infrastructure.data;

/// <summary>
/// Adds the starter reward catalog (matches the prototype) to the current shop the first time the app runs.
/// Never touches the shop's rewards again once it has some. The caller selects the shop through ITenantContext.
/// Place in: CRMFlorafern.infrastructure/data/LoyaltyRewardSeeder.cs
/// </summary>
public static class LoyaltyRewardSeeder
{
    public static async Task SeedAsync(CrmDbContext db)
    {
        if (await db.LoyaltyRewards.AnyAsync())
            return;

        db.LoyaltyRewards.AddRange(
            new LoyaltyReward { Name = "Free Stem Rose", PointsRequired = 25, Description = "One complimentary long-stem rose." },
            new LoyaltyReward { Name = "Free Bud Vase", PointsRequired = 50, Description = "A complimentary ceramic bud vase with any purchase." },
            new LoyaltyReward { Name = "\u20B1100 Discount Voucher", PointsRequired = 100, Description = "Redeem for \u20B1100 off your next purchase." },
            new LoyaltyReward { Name = "Free Mini Bouquet", PointsRequired = 150, Description = "A curated mini bouquet of seasonal flowers." },
            new LoyaltyReward { Name = "10% Off Next Order", PointsRequired = 200, Description = "10% discount on your next single order." },
            new LoyaltyReward { Name = "\u20B1300 Discount Voucher", PointsRequired = 300, Description = "Redeem for \u20B1300 off any arrangement." }
        );

        await db.SaveChangesAsync();
    }
}
