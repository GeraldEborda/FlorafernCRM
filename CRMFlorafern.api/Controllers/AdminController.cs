using System.Text.RegularExpressions;
using CRMFlorafern.api.Auditing;
using CRMFlorafern.api.Security;
using CRMFlorafern.api.Time;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.domain.Entities;
using CRMFlorafern.domain.Enums;
using CRMFlorafern.domain.Validation;
using CRMFlorafern.infrastructure.data;
using CRMFlorafern.infrastructure.Security;
using CRMFlorafern.infrastructure.Tenancy;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRMFlorafern.api.Controllers;

/// <summary>
/// Super Admin module: shops (tenants), their subscriptions, and analytics across all shops.
/// The shops, subscriptions and accounts are in the master database (_db). Everything a shop owns is in
/// that shop's own database, so the cross-shop figures are read shop by shop (PerShopAsync) and added up
/// here. Only totals per shop leave this controller - never individual customers' details.
/// </summary>
[ApiController]
[Route("api/admin")]
[SessionAuth(UserRole.SuperAdmin)]
public partial class AdminController : ControllerBase
{
    private readonly MasterDbContext _db;
    private readonly ITenantDbFactory _shops;
    private readonly TenantProvisioner _provisioner;
    private readonly AuditLogger _audit;
    private readonly ILogger<AdminController> _logger;

    public AdminController(MasterDbContext db, ITenantDbFactory shops, TenantProvisioner provisioner, AuditLogger audit,
        ILogger<AdminController> logger)
    {
        _db = db;
        _shops = shops;
        _provisioner = provisioner;
        _audit = audit;
        _logger = logger;
    }

    // =============================================================
    // SHOPS
    // =============================================================

    [HttpGet("tenants")]
    public async Task<ActionResult<List<TenantListItemDto>>> GetTenants()
    {
        var tenants = await _db.Tenants.AsNoTracking().OrderBy(t => t.Name).ToListAsync();

        var users = await CountPerTenantAsync(_db.Users.Where(u => u.TenantId != null).Select(u => u.TenantId!.Value));

        // Branches, customers and sales are counted in each shop's own database.
        var shopTotals = await PerShopAsync(async shop => new
        {
            Branches = await shop.Branches.CountAsync(),
            Customers = await shop.Customers.CountAsync(),
            Sales = await shop.SalesTransactions.NotVoided().SumAsync(s => (decimal?)s.TotalAmount) ?? 0m
        });

        var endDates = await CurrentSubscriptions()
            .Select(s => new { s.TenantId, s.EndDate })
            .ToListAsync();

        return Ok(tenants.Select(t => new TenantListItemDto
        {
            TenantId = t.TenantId,
            Name = t.Name,
            Slug = t.Slug,
            Tier = t.Tier,
            IsActive = t.IsActive,
            ContactEmail = t.ContactEmail,
            ContactNumber = t.ContactNumber,
            Address = t.Address,
            BranchCount = shopTotals.GetValueOrDefault(t.TenantId)?.Branches ?? 0,
            UserCount = users.GetValueOrDefault(t.TenantId),
            CustomerCount = shopTotals.GetValueOrDefault(t.TenantId)?.Customers ?? 0,
            TotalSales = shopTotals.GetValueOrDefault(t.TenantId)?.Sales ?? 0m,
            SubscriptionEndDate = endDates.FirstOrDefault(e => e.TenantId == t.TenantId)?.EndDate,
            CreatedAt = t.CreatedAt
        }).ToList());
    }

    /// <summary>
    /// Creates a shop in one go: the shop, its first subscription and Owner account in the master database,
    /// then the shop's own database (FlorafernCRM_&lt;shop code&gt;, with the tenant tables) and its main
    /// branch in it. If the database cannot be set up, nothing is kept: the master records are rolled back.
    /// </summary>
    [HttpPost("tenants")]
    public async Task<ActionResult<TenantListItemDto>> CreateTenant([FromBody] CreateTenantRequest request)
    {
        if (ValidateNew(request) is string error)
            return BadRequest(new { message = error });

        string slug = request.Slug.Trim().ToLowerInvariant();
        string username = request.OwnerUsername.Trim();

        if (await _db.Tenants.AnyAsync(t => t.Slug == slug))
            return Conflict(new { message = $"The shop code \"{slug}\" is already used." });

        if (await _db.Users.AnyAsync(u => u.Username == username))
            return Conflict(new { message = $"The username \"{username}\" is already taken." });

        var tenant = new Tenant
        {
            Name = request.Name.Trim(),
            Slug = slug,
            Tier = request.Tier,
            IsActive = true,
            ContactEmail = request.ContactEmail.Trim(),
            ContactNumber = request.ContactNumber.Trim(),
            Address = request.Address.Trim()
        };

        // Master records first, inside a transaction that is only committed once the shop's database is ready.
        await using var transaction = await _db.Database.BeginTransactionAsync();

        _db.Tenants.Add(tenant);
        await _db.SaveChangesAsync();

        _db.Subscriptions.Add(new Subscription
        {
            TenantId = tenant.TenantId,
            Tier = request.Tier,
            StartDate = DateTime.UtcNow,
            EndDate = request.SubscriptionEndDate,
            MonthlyFee = request.MonthlyFee,
            Status = "Active",
            Notes = "First subscription.",
            CreatedByUserId = CurrentUserId()
        });

        var (hash, salt) = PasswordHasher.Hash(request.OwnerPassword);

        _db.Users.Add(new User
        {
            FirstName = request.OwnerFirstName.Trim(),
            LastName = request.OwnerLastName.Trim(),
            Username = username,
            Email = tenant.ContactEmail,
            ContactNumber = tenant.ContactNumber,
            Role = UserRole.Owner,
            TenantId = tenant.TenantId,
            PasswordHash = hash,
            PasswordSalt = salt,
            IsActive = true,
            MustChangePassword = true   // the Super Admin chose this password: the Owner replaces it at the first sign-in
        });

        await _db.SaveChangesAsync();

        // The shop's own database, and its main branch in it.
        string? databaseName = null;
        bool databaseCreated = false;

        try
        {
            var (database, created) = await _provisioner.ProvisionAsync(_db, tenant);
            databaseName = database.DatabaseName;
            databaseCreated = created;

            await using var shop = _shops.OpenDatabase(tenant.TenantId, databaseName, tenant.Tier);

            // A database that already holds a shop's data is never reused for another shop.
            if (await shop.Branches.IgnoreQueryFilters().AnyAsync())
                throw new InvalidOperationException($"The database {databaseName} already contains another shop's data.");

            shop.Branches.Add(new Branch
            {
                TenantId = tenant.TenantId,
                Name = DbSeeder.MainBranchName,
                Address = tenant.Address,
                ContactNumber = tenant.ContactNumber,
                IsMain = true,
                IsActive = true
            });

            await shop.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Could not set up the database of the new shop {Shop} ({Slug})", tenant.Name, tenant.Slug);

            // Undo everything: the master records, and the database if this request created it.
            await transaction.RollbackAsync();

            if (databaseCreated && databaseName != null)
            {
                try { await _provisioner.DropAsync(tenant.TenantId, databaseName); }
                catch (Exception dropError) { _logger.LogError(dropError, "Could not remove the unfinished database {Database}", databaseName); }
            }

            return StatusCode(StatusCodes.Status500InternalServerError, new
            {
                message = $"The shop was not created, because its database could not be set up: {ex.GetBaseException().Message} " +
                          "Nothing was saved. If the server does not let the app create databases, create an empty one and " +
                          "set its connection string as ConnectionStrings:Tenant_<shop id> first."
            });
        }

        await _audit.LogAsync(AuditActions.ShopCreated,
            $"Created {tenant.Name} ({tenant.Slug}) on the {tenant.Tier} plan at ₱{request.MonthlyFee:N2}/month; owner sign-in \"{username}\".",
            "Shop", tenant.TenantId, tenant.TenantId);

        return CreatedAtAction(nameof(GetTenants), null, new TenantListItemDto
        {
            TenantId = tenant.TenantId,
            Name = tenant.Name,
            Slug = tenant.Slug,
            Tier = tenant.Tier,
            IsActive = true,
            ContactEmail = tenant.ContactEmail,
            ContactNumber = tenant.ContactNumber,
            Address = tenant.Address,
            BranchCount = 1,
            UserCount = 1,
            SubscriptionEndDate = request.SubscriptionEndDate,
            CreatedAt = tenant.CreatedAt
        });
    }

    [HttpPut("tenants/{id:int}")]
    public async Task<IActionResult> UpdateTenant(int id, [FromBody] UpdateTenantRequest request)
    {
        if (string.IsNullOrWhiteSpace(request?.Name))
            return BadRequest(new { message = "Shop name is required." });

        if (ValidateShopDetails(request.Name, request.ContactEmail, request.ContactNumber, request.Address) is string error)
            return BadRequest(new { message = error });

        var tenant = await _db.Tenants.FirstOrDefaultAsync(t => t.TenantId == id);
        if (tenant == null)
            return NotFound(new { message = "Shop not found." });

        tenant.Name = request.Name.Trim();
        tenant.ContactEmail = (request.ContactEmail ?? string.Empty).Trim();
        tenant.ContactNumber = (request.ContactNumber ?? string.Empty).Trim();
        tenant.Address = (request.Address ?? string.Empty).Trim();

        await _db.SaveChangesAsync();

        await _audit.LogAsync(AuditActions.ShopUpdated, $"Edited the details of {tenant.Name}.", "Shop", id, id);
        return NoContent();
    }

    /// <summary>Deactivated shops cannot sign in; their data (and their database) is kept.</summary>
    [HttpPut("tenants/{id:int}/status")]
    public async Task<IActionResult> SetTenantStatus(int id, [FromBody] SetTenantStatusRequest request)
    {
        var tenant = await _db.Tenants.FirstOrDefaultAsync(t => t.TenantId == id);
        if (tenant == null)
            return NotFound(new { message = "Shop not found." });

        tenant.IsActive = request.IsActive;
        await _db.SaveChangesAsync();

        await _audit.LogAsync(AuditActions.ShopStatusChanged,
            $"{(request.IsActive ? "Activated" : "Deactivated")} {tenant.Name}.", "Shop", id, id);
        return NoContent();
    }

    /// <summary>
    /// Sets a new password for a shop's Owner who forgot theirs (an Owner cannot be reset from the shop's
    /// own Users screen). Their open sessions end, any sign-in lockout is lifted, and they must choose
    /// their own password at the next sign-in.
    /// </summary>
    [HttpPost("tenants/{tenantId:int}/owner/reset-password")]
    public async Task<ActionResult<OwnerPasswordResetDto>> ResetOwnerPassword(int tenantId, [FromBody] ResetPasswordRequest request)
    {
        var tenant = await _db.Tenants.FirstOrDefaultAsync(t => t.TenantId == tenantId);
        if (tenant == null)
            return NotFound(new { message = "Shop not found." });

        if (UsersController.ValidateNewPassword(request?.NewPassword) is string error)
            return BadRequest(new { message = error });

        // Each shop has one Owner.
        var owner = await _db.Users
            .Where(u => u.TenantId == tenantId && u.Role == UserRole.Owner)
            .OrderBy(u => u.UserId)
            .FirstOrDefaultAsync();

        if (owner == null)
            return NotFound(new { message = $"{tenant.Name} has no Owner account." });

        var (hash, salt) = PasswordHasher.Hash(request!.NewPassword);
        owner.PasswordHash = hash;
        owner.PasswordSalt = salt;
        owner.MustChangePassword = true;   // the Super Admin chose it: the Owner replaces it at the next sign-in

        await _db.SaveChangesAsync();

        SessionStore.RemoveAllForUser(owner.UserId);
        LoginThrottle.Reset(owner.Username);   // an Owner locked out by wrong guesses can sign in right away

        await _audit.LogAsync(AuditActions.OwnerPasswordReset,
            $"Reset the password of {tenant.Name}'s Owner, {owner.FullName} ({owner.Username}). They must change it at the next sign-in.",
            "User", owner.UserId, tenant.TenantId);

        return Ok(new OwnerPasswordResetDto { OwnerName = owner.FullName, Username = owner.Username });
    }

    // =============================================================
    // SUBSCRIPTIONS
    // =============================================================

    [HttpGet("subscriptions")]
    public async Task<ActionResult<List<SubscriptionDto>>> GetSubscriptions([FromQuery] int? tenantId)
    {
        var query = _db.Subscriptions.AsNoTracking();

        if (tenantId is int id)
            query = query.Where(s => s.TenantId == id);

        var list = await query
            .OrderByDescending(s => s.StartDate)
            .ThenByDescending(s => s.SubscriptionId)
            .Select(ToSubscriptionDto)
            .ToListAsync();

        return Ok(SubscriptionStatus.Apply(list));
    }

    /// <summary>Upgrade, downgrade or renew: ends the current subscription and starts a new one on the chosen plan.</summary>
    [HttpPost("tenants/{id:int}/plan")]
    public async Task<ActionResult<SubscriptionDto>> ChangePlan(int id, [FromBody] ChangePlanRequest request)
    {
        if (!Enum.IsDefined(request.Tier))
            return BadRequest(new { message = "Choose a plan: Micro, Small or Enterprise." });

        if (request.MonthlyFee < 0)
            return BadRequest(new { message = "The monthly fee cannot be negative." });

        DateTime now = DateTime.UtcNow;

        if (request.EndDate is DateTime end && end <= now)
            return BadRequest(new { message = "The end date must be in the future." });

        var tenant = await _db.Tenants.FirstOrDefaultAsync(t => t.TenantId == id);
        if (tenant == null)
            return NotFound(new { message = "Shop not found." });

        var active = await _db.Subscriptions
            .Where(s => s.TenantId == id && s.Status == "Active")
            .ToListAsync();

        var previousTier = tenant.Tier;
        string change = request.Tier == tenant.Tier ? "Renewed" : $"Changed to {request.Tier}";

        foreach (var s in active)
        {
            s.Status = "Expired";
            if (s.EndDate == null || s.EndDate > now)
                s.EndDate = now;
            s.Notes = string.IsNullOrWhiteSpace(s.Notes) ? $"{change}." : $"{s.Notes} {change}.";
        }

        var subscription = new Subscription
        {
            TenantId = id,
            Tier = request.Tier,
            StartDate = now,
            EndDate = request.EndDate,
            MonthlyFee = request.MonthlyFee,
            Status = "Active",
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
            CreatedByUserId = CurrentUserId()
        };

        _db.Subscriptions.Add(subscription);
        tenant.Tier = request.Tier;   // takes effect on the shop's next request

        await _db.SaveChangesAsync();

        string ends = request.EndDate is DateTime e ? $"until {e.ToLocalTime():MMM d, yyyy}" : "with no end date";
        await _audit.LogAsync(AuditActions.PlanChanged,
            previousTier == request.Tier
                ? $"Renewed {tenant.Name} on {request.Tier} at ₱{request.MonthlyFee:N2}/month {ends}."
                : $"Changed {tenant.Name} from {previousTier} to {request.Tier} at ₱{request.MonthlyFee:N2}/month {ends}.",
            "Subscription", subscription.SubscriptionId, id);

        subscription.Tenant = tenant;
        return Ok(MapSubscription(subscription));
    }

    /// <summary>Ends a subscription now. A shop with no active subscription cannot sign in.</summary>
    [HttpPut("subscriptions/{id:int}/cancel")]
    public async Task<ActionResult<SubscriptionDto>> CancelSubscription(int id)
    {
        var subscription = await _db.Subscriptions
            .Include(s => s.Tenant)
            .FirstOrDefaultAsync(s => s.SubscriptionId == id);

        if (subscription == null)
            return NotFound(new { message = "Subscription not found." });

        // An Active subscription past its end date has already expired (and cancelling would move its end date).
        if (SubscriptionStatus.Of(subscription.Status, subscription.EndDate) != SubscriptionStatus.Active)
            return BadRequest(new { message = "Only an active subscription can be cancelled." });

        subscription.Status = "Cancelled";
        subscription.EndDate = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        await _audit.LogAsync(AuditActions.SubscriptionCancelled,
            $"Cancelled {subscription.Tenant?.Name}'s {subscription.Tier} subscription.",
            "Subscription", subscription.SubscriptionId, subscription.TenantId);
        return Ok(MapSubscription(subscription));
    }

    // =============================================================
    // PLATFORM BI (also feeds the Platform Dashboard)
    // =============================================================

    [HttpGet("bi")]
    public async Task<ActionResult<PlatformBiDto>> GetPlatformBi()
    {
        DateTime now = DateTime.UtcNow;

        // The last 12 local (Manila) months; firstMonth is the UTC moment the first one began.
        DateTime firstMonthLocal = ShopClock.MonthStart(11);
        DateTime firstMonth = ShopClock.ToUtc(firstMonthLocal);

        var tenants = await _db.Tenants.AsNoTracking().ToListAsync();

        var current = await CurrentSubscriptions().Include(s => s.Tenant).AsNoTracking().ToListAsync();

        // The last 12 months of sales, read from each shop's own database and combined here.
        var salesPerShop = await PerShopAsync(shop => shop.SalesTransactions
            .NotVoided()
            .Where(s => s.TransactionDate >= firstMonth)
            .Select(s => new { s.TransactionDate, s.TotalAmount })
            .ToListAsync());

        var salesPerTenant = salesPerShop
            .Where(x => x.Value.Count > 0)
            .Select(x => new { TenantId = x.Key, Total = x.Value.Sum(s => s.TotalAmount), Count = x.Value.Count })
            .ToList();

        // Grouped by local month in memory (SQL would group by the UTC month).
        var salesPerMonth = salesPerShop.Values
            .SelectMany(list => list)
            .Select(s => new { Local = ShopClock.ToLocal(s.TransactionDate), s.TotalAmount })
            .GroupBy(s => new { s.Local.Year, s.Local.Month })
            .Select(g => new { g.Key.Year, g.Key.Month, Total = g.Sum(s => s.TotalAmount) })
            .ToList();

        var dto = new PlatformBiDto
        {
            TotalTenants = tenants.Count,
            ActiveTenants = tenants.Count(t => t.IsActive),
            MonthlyRecurringRevenue = current.Where(s => s.Tenant!.IsActive).Sum(s => s.MonthlyFee),
            TotalSalesAllTenants = salesPerTenant.Sum(s => s.Total),

            TenantsPerTier = Enum.GetValues<SubscriptionTier>()
                .Select(tier => new TierCountDto { Tier = tier, Count = tenants.Count(t => t.IsActive && t.Tier == tier) })
                .ToList(),

            TopTenants = salesPerTenant
                .Join(tenants, s => s.TenantId, t => t.TenantId, (s, t) => new TenantSalesDto
                {
                    TenantId = t.TenantId,
                    TenantName = t.Name,
                    Tier = t.Tier,
                    TotalSales = s.Total,
                    TransactionCount = s.Count
                })
                .OrderByDescending(t => t.TotalSales)
                .Take(10)
                .ToList(),

            ExpiringSoon = current
                .Where(s => s.EndDate != null && s.EndDate <= now.AddDays(30))
                .OrderBy(s => s.EndDate)
                .Select(MapSubscription)
                .ToList()
        };

        for (int i = 0; i < 12; i++)
        {
            DateTime month = firstMonthLocal.AddMonths(i);

            dto.Monthly.Add(new MonthlyPlatformPointDto
            {
                Month = month,
                Sales = salesPerMonth.FirstOrDefault(m => m.Year == month.Year && m.Month == month.Month)?.Total ?? 0m,
                NewTenants = tenants.Count(t =>
                {
                    DateTime created = ShopClock.ToLocal(t.CreatedAt);
                    return created.Year == month.Year && created.Month == month.Month;
                })
            });
        }

        return Ok(dto);
    }

    // =============================================================
    // helpers
    // =============================================================

    /// <summary>
    /// Runs the same read in every shop's own database and returns the results by shop (TenantId).
    /// Shops without a database yet are skipped. This is how the Super Admin's cross-shop screens get
    /// their figures now that the shops no longer share one database.
    /// </summary>
    private async Task<Dictionary<int, T>> PerShopAsync<T>(Func<TenantDbContext, Task<T>> read)
    {
        var shops = await _db.TenantDatabases
            .AsNoTracking()
            .Select(d => new { d.TenantId, d.Tenant!.Tier })
            .ToListAsync();

        var results = new Dictionary<int, T>();

        foreach (var s in shops)
        {
            await using var shop = _shops.Open(s.TenantId, s.Tier);
            results[s.TenantId] = await read(shop);
        }

        return results;
    }

    /// <summary>Each shop's Active subscription that has not passed its end date.</summary>
    private IQueryable<Subscription> CurrentSubscriptions()
    {
        DateTime now = DateTime.UtcNow;
        return _db.Subscriptions
            .Where(s => s.Status == "Active" && (s.EndDate == null || s.EndDate >= now));
    }

    private static async Task<Dictionary<int, int>> CountPerTenantAsync(IQueryable<int> tenantIds) =>
        await tenantIds
            .GroupBy(id => id)
            .Select(g => new { TenantId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.TenantId, x => x.Count);

    private static readonly System.Linq.Expressions.Expression<Func<Subscription, SubscriptionDto>> ToSubscriptionDto =
        s => new SubscriptionDto
        {
            SubscriptionId = s.SubscriptionId,
            TenantId = s.TenantId,
            TenantName = s.Tenant != null ? s.Tenant.Name : string.Empty,
            Tier = s.Tier,
            StartDate = s.StartDate,
            EndDate = s.EndDate,
            MonthlyFee = s.MonthlyFee,
            Status = s.Status,
            Notes = s.Notes
        };

    /// <summary>The same mapping for objects already in memory, with the displayed status (SubscriptionStatus).</summary>
    private static SubscriptionDto MapSubscription(Subscription s) =>
        SubscriptionStatus.Apply(CompiledToSubscriptionDto(s));

    private static readonly Func<Subscription, SubscriptionDto> CompiledToSubscriptionDto = ToSubscriptionDto.Compile();

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex SlugPattern();

    private static string? ValidateNew(CreateTenantRequest? r)
    {
        if (r == null || string.IsNullOrWhiteSpace(r.Name))
            return "Shop name is required.";

        if (!SlugPattern().IsMatch((r.Slug ?? string.Empty).Trim().ToLowerInvariant()))
            return "Shop code may only use letters, numbers and single dashes, e.g. \"bloom-davao\".";

        if (r.Slug!.Trim().Length > 60)
            return "Shop code must be 60 characters or fewer.";

        if (ValidateShopDetails(r.Name, r.ContactEmail, r.ContactNumber, r.Address) is string shopError)
            return shopError;

        if (!Enum.IsDefined(r.Tier))
            return "Choose a plan: Micro, Small or Enterprise.";

        if (r.MonthlyFee < 0)
            return "The monthly fee cannot be negative.";

        if (r.SubscriptionEndDate is DateTime end && end <= DateTime.UtcNow)
            return "The subscription end date must be in the future.";

        // The Owner is a user like any staff account (the shop's email and number become theirs).
        if (DetailRules.UserDetails(r.OwnerFirstName, r.OwnerLastName, r.ContactEmail, r.ContactNumber) is string ownerError)
            return "Owner: " + ownerError;

        if (DetailRules.Username(r.OwnerUsername) is string usernameError)
            return "Owner: " + usernameError;

        if ((r.OwnerPassword ?? string.Empty).Length < 8)
            return "The owner's password must be at least 8 characters.";

        r.ContactEmail ??= string.Empty;
        r.ContactNumber ??= string.Empty;
        r.Address ??= string.Empty;
        r.OwnerLastName ??= string.Empty;
        return null;
    }

    /// <summary>Lengths match the Tenants columns (TenantDbContext): name 150, email 200, contact number 30, address 300.</summary>
    private static string? ValidateShopDetails(string? name, string? email, string? contactNumber, string? address)
    {
        if ((name ?? string.Empty).Trim().Length > 150)
            return "Shop name must be 150 characters or fewer.";

        if (DetailRules.Email(email, maxLength: 200) is string emailError)
            return emailError;

        if ((contactNumber ?? string.Empty).Trim().Length > 30)
            return "Contact number must be 30 characters or fewer.";

        if ((address ?? string.Empty).Trim().Length > 300)
            return "Address must be 300 characters or fewer.";

        return null;
    }

    private int? CurrentUserId() =>
        HttpContext.Items.TryGetValue(SessionAuthAttribute.UserIdKey, out var uid) && uid is int id ? id : null;
}

/// <summary>
/// The status shown for a subscription. The database keeps Status = "Active" after the end date passes
/// (nothing updates it), so an Active subscription whose EndDate is in the past is shown as "Expired".
/// Same rule as ShopAccess, which blocks sign-in once EndDate has passed, so the screens and sign-in agree.
/// Used for every subscription the API returns (Super Admin screens and the Owner's My Subscription).
/// </summary>
internal static class SubscriptionStatus
{
    public const string Active = "Active";
    public const string Expired = "Expired";

    public static string Of(string storedStatus, DateTime? endDateUtc) =>
        storedStatus == Active && endDateUtc is DateTime end && end < DateTime.UtcNow ? Expired : storedStatus;

    public static SubscriptionDto Apply(SubscriptionDto dto)
    {
        dto.Status = Of(dto.Status, dto.EndDate);
        return dto;
    }

    public static List<SubscriptionDto> Apply(List<SubscriptionDto> list)
    {
        foreach (var dto in list)
            Apply(dto);

        return list;
    }
}
