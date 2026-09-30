using CRMFlorafern.api.Email;
using CRMFlorafern.domain.Enums;
using CRMFlorafern.infrastructure.data;
using CRMFlorafern.infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace CRMFlorafern.api.Tenancy;

/// <summary>
/// What Program.cs does to the databases at start-up: bring the master database up to date, then every
/// shop's database listed in TenantDatabases.
/// </summary>
public static class DatabaseStartup
{
    /// <summary>
    /// Applies the master migrations. Refuses a database that still has the old single-database schema
    /// (one database for every shop): its tables would clash with the master's, and its data is not
    /// migrated - the master must be a new, empty database.
    /// </summary>
    public static async Task MigrateMasterAsync(MasterDbContext master)
    {
        if (await master.Database.CanConnectAsync())
        {
            var applied = await master.Database.GetAppliedMigrationsAsync();

            if (applied.Any(m => m.EndsWith("_InitialCrm", StringComparison.Ordinal)))
            {
                throw new InvalidOperationException(
                    "The master connection string points at a database with the OLD single-database schema " +
                    "(all shops in one database). Florafern CRM now uses one master database plus one database per " +
                    "shop, and existing data is not migrated. Point ConnectionStrings:Master at a NEW, empty database " +
                    "(the old one is left untouched), and set ConnectionStrings:TenantTemplate for the shops' databases.");
            }
        }

        await master.Database.MigrateAsync();
    }

    /// <summary>
    /// Applies the tenant migrations to every registered shop database, and closes campaigns that were
    /// cut off mid-send by the last shutdown. One shop failing (e.g. its database is unreachable) is
    /// logged and does not stop the others or the API.
    /// </summary>
    public static async Task MigrateShopsAsync(MasterDbContext master, ITenantDbFactory shops, ILogger logger)
    {
        var databases = await master.TenantDatabases
            .AsNoTracking()
            .Select(d => new { d.TenantId, d.DatabaseName, d.Tenant!.Name, d.Tenant.Tier })
            .ToListAsync();

        foreach (var d in databases)
        {
            try
            {
                await using var shop = shops.Open(d.TenantId, d.Tier);

                await shop.Database.MigrateAsync();
                await CampaignEmailDispatcher.RecoverInterruptedAsync(shop);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Could not update the database {Database} of shop {Shop} (id {TenantId})",
                    d.DatabaseName, d.Name, d.TenantId);
            }
        }
    }
}
