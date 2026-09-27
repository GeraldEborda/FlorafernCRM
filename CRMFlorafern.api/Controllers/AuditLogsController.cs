using CRMFlorafern.api.Security;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.domain.Entities;
using CRMFlorafern.domain.Enums;
using CRMFlorafern.infrastructure.data;
using CRMFlorafern.infrastructure.Tenancy;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRMFlorafern.api.Controllers;

/// <summary>
/// Read-only audit log. An Owner sees their own shop's entries (including what the Super Admin did to
/// their shop); the Super Admin sees every entry, optionally for one shop.
/// </summary>
[ApiController]
[Route("api/audit-logs")]
[SessionAuth(UserRole.Owner, UserRole.SuperAdmin)]
public class AuditLogsController : ControllerBase
{
    private const int DefaultLimit = 500;
    private const int MaxLimit = 2000;

    private readonly CrmDbContext _db;
    private readonly ITenantContext _tenant;

    public AuditLogsController(CrmDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }


    /// <param name="from">Local date, inclusive.</param>
    /// <param name="to">Local date, inclusive.</param>
    /// <param name="action">One of AuditActions, or empty for all.</param>
    /// <param name="search">Text to find in the user name or details.</param>
    /// <param name="tenantId">Super Admin only: one shop's entries.</param>
    [HttpGet]
    public async Task<ActionResult<List<AuditLogDto>>> Get(
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        [FromQuery] string? action,
        [FromQuery] string? search,
        [FromQuery] int? tenantId,
        [FromQuery] int? limit)
    {
        int take = Math.Clamp(limit ?? DefaultLimit, 1, MaxLimit);

        var rows = await Newest(Filtered(from, to, action, search, tenantId))
            .Take(take)
            .ToListAsync();

        return Ok(await ToDtosAsync(rows));
    }

    /// <summary>GET api/audit-logs/page?page=2&amp;pageSize=25 plus the same filters as GET api/audit-logs.</summary>
    [HttpGet("page")]
    public async Task<ActionResult<PagedResult<AuditLogDto>>> GetPage(
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        [FromQuery] string? action,
        [FromQuery] string? search,
        [FromQuery] int? tenantId,
        [FromQuery] int? page,
        [FromQuery] int? pageSize)
    {
        var (p, size) = PagedResult<AuditLogDto>.Normalize(page, pageSize);
        var query = Filtered(from, to, action, search, tenantId);

        int total = await query.CountAsync();
        var rows = await Newest(query).Skip((p - 1) * size).Take(size).ToListAsync();

        return Ok(new PagedResult<AuditLogDto>
        {
            Items = await ToDtosAsync(rows),
            Page = p,
            PageSize = size,
            TotalCount = total
        });
    }

    private IQueryable<AuditLog> Filtered(DateTime? from, DateTime? to, string? action, string? search, int? tenantId)
    {
        // The audit table is not tenant-filtered, so limit Owners to their shop here.
        var query = _db.AuditLogs.AsNoTracking();

        if (!_tenant.IsSuperAdmin)
            query = query.Where(a => a.TenantId == _tenant.TenantId);
        else if (tenantId is int t)
            query = query.Where(a => a.TenantId == t);

        if (from is DateTime f)
        {
            DateTime fromUtc = DateTime.SpecifyKind(f.Date, DateTimeKind.Local).ToUniversalTime();
            query = query.Where(a => a.CreatedAt >= fromUtc);
        }

        if (to is DateTime end)
        {
            DateTime toUtc = DateTime.SpecifyKind(end.Date.AddDays(1), DateTimeKind.Local).ToUniversalTime();
            query = query.Where(a => a.CreatedAt < toUtc);
        }

        if (!string.IsNullOrWhiteSpace(action))
            query = query.Where(a => a.Action == action);

        if (!string.IsNullOrWhiteSpace(search))
        {
            string s = search.Trim();
            query = query.Where(a => a.UserName.Contains(s) || a.Details.Contains(s));
        }

        return query;
    }

    private static IQueryable<AuditLog> Newest(IQueryable<AuditLog> query) =>
        query.OrderByDescending(a => a.CreatedAt).ThenByDescending(a => a.AuditLogId);

    private async Task<List<AuditLogDto>> ToDtosAsync(List<AuditLog> rows)
    {
        var shopNames = _tenant.IsSuperAdmin
            ? await _db.Tenants.AsNoTracking().ToDictionaryAsync(x => x.TenantId, x => x.Name)
            : new Dictionary<int, string>();

        return rows.Select(a => new AuditLogDto
        {
            AuditLogId = a.AuditLogId,
            CreatedAt = a.CreatedAt,
            TenantId = a.TenantId,
            TenantName = a.TenantId is int id && shopNames.TryGetValue(id, out var name) ? name : string.Empty,
            UserName = a.UserName,
            Role = a.Role,
            Action = a.Action,
            ActionLabel = AuditActions.Label(a.Action),
            EntityType = a.EntityType,
            EntityId = a.EntityId,
            Details = a.Details
        }).ToList();
    }
}
