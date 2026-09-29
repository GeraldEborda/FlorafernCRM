using CRMFlorafern.api.Security;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.domain.Enums;
using CRMFlorafern.domain.Tenancy;
using CRMFlorafern.infrastructure.data;
using CRMFlorafern.infrastructure.Tenancy;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRMFlorafern.api.Controllers;

/// <summary>
/// The signed-in shop's own plan and subscription history (Owner, read-only).
/// Changes are made by the Super Admin (AdminController).
/// </summary>
[ApiController]
[Route("api/subscription")]
[SessionAuth(UserRole.Owner)]
public class SubscriptionController : ControllerBase
{
    private readonly CrmDbContext _db;
    private readonly ITenantContext _tenant;

    public SubscriptionController(CrmDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    [HttpGet]
    public async Task<ActionResult<ShopSubscriptionDto>> Get()
    {
        var tenant = await _db.Tenants.AsNoTracking().FirstAsync(t => t.TenantId == _tenant.TenantId);

        // Subscriptions are tenant-filtered, so this is only this shop's history.
        var history = await _db.Subscriptions
            .AsNoTracking()
            .OrderByDescending(s => s.StartDate)
            .Select(s => new SubscriptionDto
            {
                SubscriptionId = s.SubscriptionId,
                TenantId = s.TenantId,
                TenantName = tenant.Name,
                Tier = s.Tier,
                StartDate = s.StartDate,
                EndDate = s.EndDate,
                MonthlyFee = s.MonthlyFee,
                Status = s.Status,
                Notes = s.Notes
            })
            .ToListAsync();

        // "Active" past its end date is shown as "Expired" (and is not the current plan).
        SubscriptionStatus.Apply(history);

        return Ok(new ShopSubscriptionDto
        {
            TenantName = tenant.Name,
            Tier = tenant.Tier,
            Features = TierFeatures.For(tenant.Tier).Select(f => f.ToString()).ToList(),
            Current = history.FirstOrDefault(s => s.Status == SubscriptionStatus.Active),
            History = history
        });
    }
}
