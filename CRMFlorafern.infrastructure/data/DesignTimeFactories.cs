using CRMFlorafern.infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CRMFlorafern.infrastructure.data
{
    // Used only by the "dotnet ef" tools, which need to build each context without a request or a shop.
    // Adding a migration does not connect to a database; the names below are placeholders.
    //
    //   dotnet ef migrations add <Name> --context MasterDbContext -o Migrations/Master --project CRMFlorafern.infrastructure --startup-project CRMFlorafern.api
    //   dotnet ef migrations add <Name> --context TenantDbContext -o Migrations/Tenant --project CRMFlorafern.infrastructure --startup-project CRMFlorafern.api
    //
    // The API applies both sets itself at start-up (master first, then every shop's database).

    public class MasterDbContextDesignFactory : IDesignTimeDbContextFactory<MasterDbContext>
    {
        public MasterDbContext CreateDbContext(string[] args) =>
            new(new DbContextOptionsBuilder<MasterDbContext>()
                .UseSqlServer(@"Server=(localdb)\MSSQLLocalDB;Database=FlorafernCRM;Trusted_Connection=True;TrustServerCertificate=True;")
                .Options);
    }

    public class TenantDbContextDesignFactory : IDesignTimeDbContextFactory<TenantDbContext>
    {
        public TenantDbContext CreateDbContext(string[] args) =>
            new(new TenantContext(),
                @"Server=(localdb)\MSSQLLocalDB;Database=FlorafernCRM_design_time;Trusted_Connection=True;TrustServerCertificate=True;");
    }
}
