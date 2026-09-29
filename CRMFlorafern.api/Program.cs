using CRMFlorafern.api.Auditing;
using CRMFlorafern.infrastructure.data;
using CRMFlorafern.infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();

// Which shop the current request is for. Filled in by SessionAuth; read by CrmDbContext's filters.
builder.Services.AddScoped<ITenantContext, TenantContext>();

// Records who did what (Audit Logs screen).
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<AuditLogger>();

builder.Services.AddDbContext<CrmDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("CrmDb")));

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<CrmDbContext>();
    var tenantContext = scope.ServiceProvider.GetRequiredService<ITenantContext>();

    await db.Database.MigrateAsync();

    if (app.Environment.IsDevelopment())
    {
        // Super Admin + the three demo shops (Enterprise, Small, Micro) with branches, subscriptions and staff.
        // Development only: their passwords are public (see DbSeeder).
        var shops = await DbSeeder.SeedAsync(db, tenantContext);

        foreach (var shop in shops)
        {
            tenantContext.SetTenant(shop.TenantId, shop.Tier, shop.MainBranchId);

            // Products, customers and a year of sales for the analytics (only if the shop has few sales).
            await DemoDataSeeder.SeedAsync(db, shop.Tier, shop.BranchIds);

            // The starter reward catalog (only if the shop has no rewards yet).
            await LoyaltyRewardSeeder.SeedAsync(db);

            db.ChangeTracker.Clear();
        }

        tenantContext.Clear();
    }
    else
    {
        // No demo data. The first Super Admin comes from configuration (SeedAdmin:Username / SeedAdmin:Password,
        // e.g. environment variables SeedAdmin__Username and SeedAdmin__Password); there is no built-in password.
        var (created, error) = await DbSeeder.EnsureSuperAdminAsync(
            db, app.Configuration["SeedAdmin:Username"], app.Configuration["SeedAdmin:Password"]);

        if (error != null)
            app.Logger.LogError("Super Admin not created: {Reason}", error);
        else if (created)
            app.Logger.LogWarning(
                "Created Super Admin \"{Username}\" from SeedAdmin settings. They must change the password at the first " +
                "sign-in. Remove SeedAdmin:Password from the configuration now.", app.Configuration["SeedAdmin:Username"]!.Trim());
    }
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();

app.Run();
