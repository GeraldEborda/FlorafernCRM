using System.Text;
using CRMFlorafern.domain.Entities;
using CRMFlorafern.domain.Enums;
using CRMFlorafern.infrastructure.data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CRMFlorafern.infrastructure.Tenancy;

/// <summary>
/// Opens a named shop's database, for the places that are not "the signed-in shop's request":
/// the Super Admin's cross-shop screens (they loop over the shops and add up the results), sign-in (the
/// shop is known from the user's record, before the request has a shop), start-up (migrations, demo
/// data), and creating a shop. Requests of a shop never use this: they get the scoped TenantDbContext,
/// which can only be the signed-in shop's database.
///
///   await using var db = _shops.Open(tenant.TenantId, tenant.Tier);
///   int branches = await db.Branches.CountAsync();
///
/// The caller disposes the context.
/// </summary>
public interface ITenantDbFactory
{
    /// <summary>The shop's registered database (TenantDatabases). Queries and new rows are limited to that shop.</summary>
    TenantDbContext Open(int tenantId, SubscriptionTier tier = SubscriptionTier.Micro, int? branchId = null);

    /// <summary>A database by name, before it is registered (while the shop is being created).</summary>
    TenantDbContext OpenDatabase(int tenantId, string databaseName, SubscriptionTier tier = SubscriptionTier.Micro);
}

public sealed class TenantDbFactory : ITenantDbFactory
{
    private readonly ITenantConnections _connections;
    private readonly ILoggerFactory? _loggers;

    public TenantDbFactory(ITenantConnections connections, ILoggerFactory? loggers = null)
    {
        _connections = connections;
        _loggers = loggers;
    }

    public TenantDbContext Open(int tenantId, SubscriptionTier tier = SubscriptionTier.Micro, int? branchId = null) =>
        new(Shop(tenantId, tier, branchId), _connections, _loggers);

    public TenantDbContext OpenDatabase(int tenantId, string databaseName, SubscriptionTier tier = SubscriptionTier.Micro) =>
        new(Shop(tenantId, tier, null), _connections.Build(tenantId, databaseName), _loggers);

    private static TenantContext Shop(int tenantId, SubscriptionTier tier, int? branchId)
    {
        var shop = new TenantContext();
        shop.SetTenant(tenantId, tier, branchId);
        return shop;
    }
}

/// <summary>
/// Creates a shop's database: picks its name, registers it in TenantDatabases and applies the tenant
/// migrations (which creates the database when the server allows it; on hosts where databases are made by
/// hand, the empty database named by ConnectionStrings:Tenant_&lt;id&gt; is filled instead).
/// </summary>
public sealed class TenantProvisioner
{
    public const string Prefix = "FlorafernCRM_";

    private readonly ITenantDbFactory _shops;
    private readonly ITenantConnections _connections;

    public TenantProvisioner(ITenantDbFactory shops, ITenantConnections connections)
    {
        _shops = shops;
        _connections = connections;
    }

    /// <summary>"petal-stem" -> "FlorafernCRM_petal_stem": lower case, anything but letters and digits becomes "_".</summary>
    public static string DatabaseNameFor(string slug)
    {
        var name = new StringBuilder(Prefix);

        foreach (char ch in (slug ?? string.Empty).Trim().ToLowerInvariant())
        {
            bool plain = ch is (>= 'a' and <= 'z') or (>= '0' and <= '9');

            if (plain)
                name.Append(ch);
            else if (name[^1] != '_')
                name.Append('_');
        }

        string result = name.ToString().TrimEnd('_');

        if (result.Length <= Prefix.Length - 1)
            result = Prefix + "shop";

        return result.Length > 100 ? result[..100] : result;
    }

    /// <summary>
    /// Registers and creates the shop's database. The TenantDatabases row is added to (and saved through)
    /// the given master context, so it is part of the caller's transaction, if any.
    /// Created = false when the database already existed (e.g. one made by hand on the host).
    /// </summary>
    public async Task<(TenantDatabase Row, bool Created)> ProvisionAsync(MasterDbContext master, Tenant tenant)
    {
        string name = DatabaseNameFor(tenant.Slug);

        // Slugs are unique, but two slugs can sanitize to the same name ("a-b" and "a_b").
        if (await master.TenantDatabases.AnyAsync(d => d.DatabaseName == name))
            name = $"{name}_{tenant.TenantId}";

        var row = new TenantDatabase { TenantId = tenant.TenantId, DatabaseName = name, CreatedAt = DateTime.UtcNow };
        master.TenantDatabases.Add(row);
        await master.SaveChangesAsync();

        await using var db = _shops.OpenDatabase(tenant.TenantId, name, tenant.Tier);

        bool existed = await db.Database.CanConnectAsync();

        try
        {
            await db.Database.MigrateAsync();
        }
        catch when (!existed)
        {
            // Half-made: do not leave a database behind that no shop is registered for.
            try { await db.Database.EnsureDeletedAsync(); } catch { /* the caller reports the first error */ }
            throw;
        }

        _connections.Forget(tenant.TenantId);
        return (row, !existed);
    }

    /// <summary>Removes a database that ProvisionAsync has just created, when the rest of creating the shop failed.</summary>
    public async Task DropAsync(int tenantId, string databaseName)
    {
        await using var db = _shops.OpenDatabase(tenantId, databaseName);
        await db.Database.EnsureDeletedAsync();
        _connections.Forget(tenantId);
    }
}
