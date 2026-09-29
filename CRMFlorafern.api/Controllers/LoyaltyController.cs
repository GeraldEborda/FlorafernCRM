using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CRMFlorafern.api.Auditing;
using CRMFlorafern.api.Security;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.domain.Entities;
using CRMFlorafern.domain.Enums;
using CRMFlorafern.infrastructure.data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRMFlorafern.api.Controllers;

/// <summary>
/// Loyalty &amp; Rewards. Point history comes from the sales table (every sale records points earned
/// and, if used at the POS, points redeemed) plus RewardRedemptions (rewards claimed for points).
/// Only Owner and Manager can add or change rewards; any staff member can redeem one for a customer.
/// Place in: CRMFlorafern.api/Controllers/LoyaltyController.cs
/// </summary>
[ApiController]
[Route("api/loyalty")]
[SessionAuth(UserRole.Owner, UserRole.Manager, UserRole.Florist)]
[RequireFeature(Feature.Actions)]   // Small and Enterprise plans
public class LoyaltyController : ControllerBase
{
    private readonly CrmDbContext _db;
    private readonly AuditLogger _audit;

    public LoyaltyController(CrmDbContext db, AuditLogger audit)
    {
        _db = db;
        _audit = audit;
    }

    // =============================================================
    // GET: api/loyalty/summary   (Dashboard tab)
    // =============================================================

    [HttpGet("summary")]
    public async Task<ActionResult<LoyaltySummaryDto>> GetSummary()
    {
        var sales = await _db.SalesTransactions.NotVoided()
            .AsNoTracking()
            .Select(s => new { s.CustomerId, s.TotalAmount, s.Discount })
            .ToListAsync();

        long issued = sales.Sum(s => (long)Math.Floor(s.TotalAmount / 100m));
        long redeemed = sales.Sum(s => (long)s.Discount)
                        + await _db.RewardRedemptions.SumAsync(r => (long)r.PointsSpent);

        var rewards = await _db.LoyaltyRewards.AsNoTracking().ToListAsync();

        var customers = await _db.Customers
            .AsNoTracking()
            .Where(c => c.IsActive)
            .Select(c => new { c.CustomerId, c.FirstName, c.LastName, c.LoyaltyPoints })
            .ToListAsync();

        var spentByCustomer = sales
            .GroupBy(s => s.CustomerId)
            .ToDictionary(g => g.Key, g => g.Sum(s => s.TotalAmount));

        var activeRewards = rewards.Where(r => r.IsActive).OrderBy(r => r.PointsRequired).ToList();

        var profiles = customers
            .Where(c => c.LoyaltyPoints > 0 || (spentByCustomer.TryGetValue(c.CustomerId, out var s) && s > 0m))
            .OrderByDescending(c => c.LoyaltyPoints)
            .Select(c =>
            {
                spentByCustomer.TryGetValue(c.CustomerId, out var spent);
                return BuildProfile(c.CustomerId, $"{c.FirstName} {c.LastName}".Trim(), c.LoyaltyPoints, spent, activeRewards);
            })
            .ToList();

        return Ok(new LoyaltySummaryDto
        {
            TotalPointsIssued = issued,
            PointsRedeemed = redeemed,
            ActiveRewards = rewards.Count(r => r.IsActive),
            TotalRewardsClaimed = rewards.Sum(r => r.ClaimedCount),
            Profiles = profiles
        });
    }

    private static LoyaltyProfileDto BuildProfile(
        int customerId, string name, int points, decimal spent, List<LoyaltyReward> activeRewards)
    {
        var next = activeRewards.FirstOrDefault(r => r.PointsRequired > points);

        var profile = new LoyaltyProfileDto
        {
            CustomerId = customerId,
            CustomerName = name,
            CurrentPoints = points,
            TotalSpent = spent
        };

        if (next == null)
        {
            profile.MaxTier = activeRewards.Count > 0;
            profile.ProgressPercent = 100;
            profile.ProgressLabel = activeRewards.Count > 0 ? "\u2713 Max tier" : "No active rewards yet";
        }
        else
        {
            var prevThreshold = activeRewards
                .Where(r => r.PointsRequired <= points)
                .Select(r => r.PointsRequired)
                .DefaultIfEmpty(0)
                .Max();

            int span = Math.Max(1, next.PointsRequired - prevThreshold);
            double pct = Math.Max(0, Math.Min(100, (points - prevThreshold) * 100.0 / span));

            profile.ProgressPercent = pct;
            profile.ProgressLabel = $"{next.PointsRequired - points} to \"{next.Name}\"";
        }

        return profile;
    }

    // =============================================================
    // GET: api/loyalty/rewards
    // =============================================================

    [HttpGet("rewards")]
    public async Task<ActionResult<List<LoyaltyRewardDto>>> GetRewards()
    {
        var rewards = await _db.LoyaltyRewards
            .AsNoTracking()
            .OrderBy(r => r.PointsRequired)
            .ToListAsync();

        return Ok(rewards.Select(ToDto).ToList());
    }

    // =============================================================
    // POST: api/loyalty/rewards
    // =============================================================

    [HttpPost("rewards")]
    [SessionAuth(UserRole.Owner, UserRole.Manager)]
    public async Task<ActionResult<LoyaltyRewardDto>> CreateReward([FromBody] SaveRewardRequest request)
    {
        string? error = Validate(request);
        if (error != null)
            return BadRequest(new { message = error });

        var reward = new LoyaltyReward
        {
            Name = request.Name!.Trim(),
            PointsRequired = request.PointsRequired,
            Description = (request.Description ?? string.Empty).Trim(),
            IsActive = true,
            ClaimedCount = 0,
            CreatedAt = DateTime.UtcNow
        };

        _db.LoyaltyRewards.Add(reward);
        await _db.SaveChangesAsync();

        await _audit.LogAsync(AuditActions.RewardCreated,
            $"Added reward '{reward.Name}' for {reward.PointsRequired:N0} points.", "Reward", reward.LoyaltyRewardId);

        return Ok(ToDto(reward));
    }

    // =============================================================
    // PUT: api/loyalty/rewards/5
    // =============================================================

    [HttpPut("rewards/{id:int}")]
    [SessionAuth(UserRole.Owner, UserRole.Manager)]
    public async Task<ActionResult<LoyaltyRewardDto>> UpdateReward(int id, [FromBody] SaveRewardRequest request)
    {
        string? error = Validate(request);
        if (error != null)
            return BadRequest(new { message = error });

        var reward = await _db.LoyaltyRewards.FirstOrDefaultAsync(r => r.LoyaltyRewardId == id);

        if (reward == null)
            return NotFound(new { message = "Reward not found." });

        var before = (reward.Name, reward.PointsRequired);

        reward.Name = request.Name!.Trim();
        reward.PointsRequired = request.PointsRequired;
        reward.Description = (request.Description ?? string.Empty).Trim();

        await _db.SaveChangesAsync();

        await _audit.LogAsync(AuditActions.RewardUpdated,
            $"Edited reward '{before.Name}' ({before.PointsRequired:N0} points)" +
            (before.Name != reward.Name || before.PointsRequired != reward.PointsRequired
                ? $" → '{reward.Name}' ({reward.PointsRequired:N0} points)."
                : "."),
            "Reward", id);

        return Ok(ToDto(reward));
    }

    // =============================================================
    // PUT: api/loyalty/rewards/5/active
    // =============================================================

    [HttpPut("rewards/{id:int}/active")]
    [SessionAuth(UserRole.Owner, UserRole.Manager)]
    public async Task<IActionResult> SetActive(int id, [FromBody] bool isActive)
    {
        var reward = await _db.LoyaltyRewards.FirstOrDefaultAsync(r => r.LoyaltyRewardId == id);

        if (reward == null)
            return NotFound(new { message = "Reward not found." });

        reward.IsActive = isActive;
        await _db.SaveChangesAsync();

        return NoContent();
    }

    // =============================================================
    // POST: api/loyalty/rewards/5/claim   (redeem for a customer; staff hand it over at the counter)
    // =============================================================

    /// <summary>
    /// Spends the customer's points on the reward. Lifetime spend (and so the customer's tier) comes
    /// from sales and is not touched.
    /// </summary>
    [HttpPost("rewards/{id:int}/claim")]
    public Task<ActionResult<LoyaltyRewardDto>> Claim(int id, [FromBody] ClaimRewardRequest request) =>
        Concurrency.RetryOnceAsync(_db, () => ClaimCoreAsync(id, request));

    private async Task<ActionResult<LoyaltyRewardDto>> ClaimCoreAsync(int id, ClaimRewardRequest request)
    {
        if (request == null || request.CustomerId <= 0)
            return BadRequest(new { message = "Please choose a customer." });

        var reward = await _db.LoyaltyRewards.FirstOrDefaultAsync(r => r.LoyaltyRewardId == id);

        if (reward == null)
            return NotFound(new { message = "Reward not found." });

        if (!reward.IsActive)
            return BadRequest(new { message = "This reward is not active." });

        var customer = await _db.Customers.FirstOrDefaultAsync(c => c.CustomerId == request.CustomerId);

        if (customer == null)
            return NotFound(new { message = "Customer not found." });

        string name = $"{customer.FirstName} {customer.LastName}".Trim();

        if (!customer.IsActive)
            return BadRequest(new { message = $"{name} is inactive. Activate them first to redeem a reward." });

        if (customer.LoyaltyPoints < reward.PointsRequired)
            return BadRequest(new { message = $"{name} has {customer.LoyaltyPoints:N0} points; this reward needs {reward.PointsRequired:N0}." });

        int before = customer.LoyaltyPoints;
        customer.LoyaltyPoints -= reward.PointsRequired;
        reward.ClaimedCount++;

        _db.RewardRedemptions.Add(new RewardRedemption
        {
            CustomerId = customer.CustomerId,
            LoyaltyRewardId = reward.LoyaltyRewardId,
            RewardName = reward.Name,
            PointsSpent = reward.PointsRequired,
            BalanceBefore = before,
            BalanceAfter = customer.LoyaltyPoints,
            CreatedAt = DateTime.UtcNow,
            RecordedByUserId = CurrentUserId()
        });

        await _db.SaveChangesAsync();

        await _audit.LogAsync(AuditActions.RewardClaimed,
            $"{name} claimed '{reward.Name}' for {reward.PointsRequired:N0} points (balance {before:N0} → {customer.LoyaltyPoints:N0}).",
            "Customer", customer.CustomerId);

        return Ok(ToDto(reward));
    }

    // =============================================================
    // GET: api/loyalty/history   (Point History tab: sales + reward claims)
    // =============================================================

    [HttpGet("history")]
    public async Task<ActionResult<List<LoyaltyHistoryItemDto>>> GetHistory()
    {
        var sales = await _db.SalesTransactions.NotVoided()
            .AsNoTracking()
            .OrderByDescending(s => s.TransactionDate)
            .Take(500)
            .Select(s => new
            {
                s.SalesTransactionId,
                s.CustomerId,
                s.TransactionDate,
                s.TotalAmount,
                s.Discount
            })
            .ToListAsync();

        var claims = await _db.RewardRedemptions
            .AsNoTracking()
            .OrderByDescending(r => r.CreatedAt)
            .Take(300)
            .Select(r => new { r.CustomerId, r.RewardName, r.PointsSpent, r.CreatedAt })
            .ToListAsync();

        var ids = sales.Select(s => s.CustomerId).Concat(claims.Select(c => c.CustomerId)).Distinct().ToList();

        var names = (await _db.Customers
                .AsNoTracking()
                .Where(c => ids.Contains(c.CustomerId))
                .Select(c => new { c.CustomerId, c.FirstName, c.LastName })
                .ToListAsync())
            .ToDictionary(c => c.CustomerId, c => $"{c.FirstName} {c.LastName}".Trim());

        var list = new List<LoyaltyHistoryItemDto>();

        foreach (var s in sales)
        {
            string name = names.TryGetValue(s.CustomerId, out var n) ? n : "Customer";
            string reference = $"TXN-{s.SalesTransactionId:D6}";

            int earned = (int)Math.Floor(s.TotalAmount / 100m);

            if (earned > 0)
            {
                list.Add(new LoyaltyHistoryItemDto
                {
                    CustomerId = s.CustomerId,
                    CustomerName = name,
                    SalesTransactionId = s.SalesTransactionId,
                    TransactionReference = reference,
                    Type = "earned",
                    Points = earned,
                    Date = s.TransactionDate
                });
            }

            if (s.Discount > 0)
            {
                list.Add(new LoyaltyHistoryItemDto
                {
                    CustomerId = s.CustomerId,
                    CustomerName = name,
                    SalesTransactionId = s.SalesTransactionId,
                    TransactionReference = reference,
                    Type = "redeemed",
                    Points = -(int)s.Discount,
                    Date = s.TransactionDate
                });
            }
        }

        foreach (var c in claims)
        {
            list.Add(new LoyaltyHistoryItemDto
            {
                CustomerId = c.CustomerId,
                CustomerName = names.TryGetValue(c.CustomerId, out var n) ? n : "Customer",
                TransactionReference = c.RewardName,
                Type = "claimed",
                Points = -c.PointsSpent,
                Date = c.CreatedAt
            });
        }

        return Ok(list.OrderByDescending(x => x.Date).Take(300).ToList());
    }

    // =============================================================
    // helpers
    // =============================================================

    private static string? Validate(SaveRewardRequest? r)
    {
        if (r == null)
            return "Reward information is required.";

        string name = (r.Name ?? string.Empty).Trim();

        if (name.Length == 0) return "Reward name is required.";
        if (name.Length > 150) return "Reward name must be 150 characters or fewer.";
        if (r.PointsRequired < 1 || r.PointsRequired > 100000) return "Points required must be between 1 and 100,000.";
        if ((r.Description ?? string.Empty).Length > 400) return "Description must be 400 characters or fewer.";

        return null;
    }

    private int? CurrentUserId() =>
        HttpContext.Items.TryGetValue(SessionAuthAttribute.UserIdKey, out var uid) && uid is int id ? id : null;

    private static LoyaltyRewardDto ToDto(LoyaltyReward r) => new()
    {
        LoyaltyRewardId = r.LoyaltyRewardId,
        Name = r.Name,
        PointsRequired = r.PointsRequired,
        Description = r.Description,
        IsActive = r.IsActive,
        ClaimedCount = r.ClaimedCount
    };
}
