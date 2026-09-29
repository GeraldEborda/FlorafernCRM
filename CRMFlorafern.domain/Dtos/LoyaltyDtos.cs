using System;
using System.Collections.Generic;

namespace CRMFlorafern.domain.Dtos;

// Place in: CRMFlorafern.domain/Dtos/LoyaltyDtos.cs

public class LoyaltySummaryDto
{
    public long TotalPointsIssued { get; set; }
    public long PointsRedeemed { get; set; }
    public int ActiveRewards { get; set; }
    public int TotalRewardsClaimed { get; set; }
    public List<LoyaltyProfileDto> Profiles { get; set; } = new();
}

public class LoyaltyProfileDto
{
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public int CurrentPoints { get; set; }
    public decimal TotalSpent { get; set; }

    /// <summary>0-100, progress toward the next reward tier.</summary>
    public double ProgressPercent { get; set; }

    public string ProgressLabel { get; set; } = string.Empty;
    public bool MaxTier { get; set; }
}

public class LoyaltyRewardDto
{
    public int LoyaltyRewardId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int PointsRequired { get; set; }
    public string Description { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public int ClaimedCount { get; set; }
}

public class SaveRewardRequest
{
    public string? Name { get; set; }
    public int PointsRequired { get; set; }
    public string? Description { get; set; }
}

public class ClaimRewardRequest
{
    public int CustomerId { get; set; }
}

public class LoyaltyHistoryItemDto
{
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;

    /// <summary>0 for a reward claim (not part of a sale).</summary>
    public int SalesTransactionId { get; set; }

    /// <summary>"TXN-000123" for a sale, the reward's name for a reward claim.</summary>
    public string TransactionReference { get; set; } = string.Empty;

    /// <summary>"earned", "redeemed" (points used at the POS) or "claimed" (a reward).</summary>
    public string Type { get; set; } = "earned";

    public int Points { get; set; }
    public DateTime Date { get; set; }
}
