using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using CRMFlorafern.infrastructure.data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace CRMFlorafern.infrastructure.Tenancy;

/// <summary>Thrown when a shop has no row in TenantDatabases (its database was never created).</summary>
public class TenantDatabaseMissingException : InvalidOperationException
{
    public TenantDatabaseMissingException(int tenantId)
        : base($"Shop {tenantId} has no database registered in TenantDatabases.")
    {
    }
}

/// <summary>
/// The connection string of each shop's own database.
///
///   ConnectionStrings:Master           the master database (falls back to the old "CrmDb" key)
///   ConnectionStrings:TenantTemplate   a connection string with {0} where the database name goes, e.g.
///                                      "Server=(localdb)\\MSSQLLocalDB;Database={0};Trusted_Connection=True;TrustServerCertificate=True;"
///                                      (when missing: the Master connection string with the database name swapped)
///   ConnectionStrings:Tenant_&lt;TenantId&gt;  optional: the whole connection string of one shop, for hosts where
///                                      every database has its own server or login. It wins over the template.
///
/// The database name comes from the master's TenantDatabases table, looked up once per shop and cached.
/// </summary>
public interface ITenantConnections
{
    /// <summary>The registered shop database. Throws TenantDatabaseMissingException when the shop has none.</summary>
    string For(int tenantId);

    /// <summary>The connection string a database of this name would have (used while a shop is being created).</summary>
    string Build(int tenantId, string databaseName);

    /// <summary>True when ConnectionStrings:Tenant_&lt;id&gt; is set, so the database name is decided by that setting.</summary>
    bool HasOverride(int tenantId);

    /// <summary>Forgets the cached database name of a shop (after its row changed or was removed).</summary>
    void Forget(int tenantId);
}

public sealed partial class TenantConnections : ITenantConnections
{
    private readonly IConfiguration _configuration;
    private readonly IDbContextFactory<MasterDbContext> _master;
    private readonly ConcurrentDictionary<int, string> _databaseNames = new();

    public TenantConnections(IConfiguration configuration, IDbContextFactory<MasterDbContext> master)
    {
        _configuration = configuration;
        _master = master;
    }

    /// <summary>ConnectionStrings:Master, or the old single-database key "CrmDb" when Master is not set.</summary>
    public static string MasterConnectionString(IConfiguration configuration, out bool usedOldKey)
    {
        string? master = configuration.GetConnectionString("Master");
        usedOldKey = string.IsNullOrWhiteSpace(master);

        if (usedOldKey)
            master = configuration.GetConnectionString("CrmDb");

        if (string.IsNullOrWhiteSpace(master))
        {
            throw new InvalidOperationException(
                "No database is configured. Set ConnectionStrings:Master (the master database) and " +
                "ConnectionStrings:TenantTemplate (the shops' databases, with {0} for the database name).");
        }

        return master;
    }

    public string For(int tenantId)
    {
        if (!_databaseNames.TryGetValue(tenantId, out string? name))
        {
            using var master = _master.CreateDbContext();

            name = master.TenantDatabases
                .AsNoTracking()
                .Where(d => d.TenantId == tenantId)
                .Select(d => d.DatabaseName)
                .FirstOrDefault() ?? throw new TenantDatabaseMissingException(tenantId);

            _databaseNames[tenantId] = name;
        }

        return Build(tenantId, name);
    }

    public bool HasOverride(int tenantId) =>
        !string.IsNullOrWhiteSpace(_configuration.GetConnectionString($"Tenant_{tenantId}"));

    public string Build(int tenantId, string databaseName)
    {
        string? own = _configuration.GetConnectionString($"Tenant_{tenantId}");
        if (!string.IsNullOrWhiteSpace(own))
            return own;

        // The name goes into a connection string: nothing but letters, digits and underscores may get there.
        if (!SafeName().IsMatch(databaseName))
            throw new InvalidOperationException($"\"{databaseName}\" is not a valid shop database name.");

        string? template = _configuration.GetConnectionString("TenantTemplate");

        if (!string.IsNullOrWhiteSpace(template))
        {
            if (!template.Contains("{0}"))
                throw new InvalidOperationException("ConnectionStrings:TenantTemplate must contain {0} where the database name goes.");

            return string.Format(template, databaseName);
        }

        // No template: the same server and sign-in as the master database, with the shop's database name.
        return new SqlConnectionStringBuilder(MasterConnectionString(_configuration, out _))
        {
            InitialCatalog = databaseName
        }.ConnectionString;
    }

    public void Forget(int tenantId) => _databaseNames.TryRemove(tenantId, out _);

    [GeneratedRegex("^[A-Za-z0-9_]{1,128}$")]
    private static partial Regex SafeName();
}
