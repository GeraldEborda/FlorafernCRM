using CRMFlorafern.api.Security;
using CRMFlorafern.api.Time;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.domain.Entities;
using CRMFlorafern.domain.Enums;
using CRMFlorafern.infrastructure.data;
using CRMFlorafern.infrastructure.Tenancy;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRMFlorafern.api.Controllers;

/// <summary>
/// Read-only audit log. Each shop's own entries are in its database and the platform's (Super Admin
/// actions) are in the master database, so the list is put together from both:
///
///   Owner        their shop's database + the master entries about their shop (what the Super Admin
///                did to it, e.g. a plan change)
///   Super Admin  the master database + every shop's database, or one shop's when tenantId is given
/// </summary>
[ApiController]
[Route("api/audit-logs")]
[SessionAuth(UserRole.Owner, UserRole.SuperAdmin)]
public class AuditLogsController : ControllerBase
{
    private const int DefaultLimit = 500;
    private const int MaxLimit = 2000;

    private readonly MasterDbContext _master;
    private readonly TenantDbContext _shop;
    private readonly ITenantDbFactory _shops;
    private readonly ITenantContext _tenant;

    public AuditLogsController(MasterDbContext master, TenantDbContext shop, ITenantDbFactory shops, ITenantContext tenant)
    {
        _master = master;
        _shop = shop;
        _shops = shops;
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

        var (rows, _) = await ReadAsync(from, to, action, search, tenantId, skip: 0, take);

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

        var (rows, total) = await ReadAsync(from, to, action, search, tenantId, skip: (p - 1) * size, take: size);

        return Ok(new PagedResult<AuditLogDto>
        {
            Items = await ToDtosAsync(rows),
            Page = p,
            PageSize = size,
            TotalCount = total
        });
    }

    /// <summary>
    /// The newest matching entries across the databases the caller may read, and how many match in all.
    /// Each database returns its own newest (skip + take) rows; those are merged and the page is cut from
    /// the merged list, which is exactly the page of the combined log.
    /// </summary>
    private async Task<(List<AuditLog> Rows, int Total)> ReadAsync(
        DateTime? from, DateTime? to, string? action, string? search, int? tenantId, int skip, int take)
    {
        var merged = new List<AuditLog>();
        int total = 0;

        async Task AddAsync(IQueryable<AuditLog> source)
        {
            var query = Filtered(source, from, to, action, search);

            total += await query.CountAsync();
            merged.AddRange(await Newest(query).Take(skip + take).ToListAsync());
        }

        if (!_tenant.IsSuperAdmin)
        {
            // The Owner's own shop: its database, plus the platform's entries about this shop.
            int own = _tenant.TenantId!.Value;

            await AddAsync(_shop.AuditLogs.AsNoTracking().Where(a => a.TenantId == own));
            await AddAsync(_master.AuditLogs.AsNoTracking().Where(a => a.TenantId == own));
        }
        else
        {
            await AddAsync(tenantId is int one
                ? _master.AuditLogs.AsNoTracking().Where(a => a.TenantId == one)
                : _master.AuditLogs.AsNoTracking());

            var shops = await _master.TenantDatabases
                .AsNoTracking()
                .Where(d => tenantId == null || d.TenantId == tenantId)
                .Select(d => new { d.TenantId, d.Tenant!.Tier })
                .ToListAsync();

            foreach (var s in shops)
            {
                await using var shop = _shops.Open(s.TenantId, s.Tier);
                await AddAsync(shop.AuditLogs.AsNoTracking());
            }
        }

        var rows = merged
            .OrderByDescending(a => a.CreatedAt)
            .ThenByDescending(a => a.AuditLogId)
            .Skip(skip)
            .Take(take)
            .ToList();

        return (rows, total);
    }

    private static IQueryable<AuditLog> Filtered(IQueryable<AuditLog> query, DateTime? from, DateTime? to, string? action, string? search)
    {
        if (from is DateTime f)
        {
            DateTime fromUtc = ShopClock.ToUtc(f.Date);
            query = query.Where(a => a.CreatedAt >= fromUtc);
        }

        if (to is DateTime end)
        {
            DateTime toUtc = ShopClock.ToUtc(end.Date.AddDays(1));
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
            ? await _master.Tenants.AsNoTracking().ToDictionaryAsync(x => x.TenantId, x => x.Name)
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
