using CRMFlorafern.api.Auditing;
using CRMFlorafern.api.Email;
using CRMFlorafern.api.Marketing;
using CRMFlorafern.api.Tenancy;
using CRMFlorafern.infrastructure.data;
using CRMFlorafern.infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();

// Which shop the current request is for. Filled in by SessionAuth; it decides which shop database the
// request's TenantDbContext opens, and its query filters.
builder.Services.AddScoped<ITenantContext, TenantContext>();

// Records who did what (Audit Logs screen).
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<AuditLogger>();

// Outgoing email over SMTP (campaigns, occasion reminders). Settings: the "Smtp" section - the password
// from user-secrets or the Smtp__Password environment variable, never from appsettings.json.
builder.Services.Configure<SmtpOptions>(builder.Configuration.GetSection(SmtpOptions.Section));
builder.Services.AddScoped<IEmailSender, SmtpEmailSender>();
builder.Services.AddSingleton<CampaignEmailDispatcher>();

// DATABASE PER SHOP
//   Master database (shops, subscriptions, accounts, which database each shop has): ConnectionStrings:Master.
//   One database per shop: ConnectionStrings:TenantTemplate with {0} for the database name, or
//   ConnectionStrings:Tenant_<TenantId> for a shop whose database has its own connection string.
string masterConnection = TenantConnections.MasterConnectionString(builder.Configuration, out bool usedOldKey);

// Also registers MasterDbContext itself (scoped) for the controllers.
builder.Services.AddDbContextFactory<MasterDbContext>(options => options.UseSqlServer(masterConnection));

builder.Services.AddSingleton<ITenantConnections, TenantConnections>();
builder.Services.AddSingleton<ITenantDbFactory, TenantDbFactory>();
builder.Services.AddSingleton<TenantProvisioner>();

// The signed-in shop's own database. It connects when first used, which is after SessionAuth has put
// the user's shop into ITenantContext - so a request can only ever open its own shop's database.
builder.Services.AddScoped(services => new TenantDbContext(
    services.GetRequiredService<ITenantContext>(),
    services.GetRequiredService<ITenantConnections>(),
    services.GetService<ILoggerFactory>()));

var app = builder.Build();

if (usedOldKey)
{
    app.Logger.LogWarning(
        "ConnectionStrings:Master is not set; using the old ConnectionStrings:CrmDb as the master database. " +
        "Rename it to Master (and set TenantTemplate) when you can.");
}

using (var scope = app.Services.CreateScope())
{
    var master = scope.ServiceProvider.GetRequiredService<MasterDbContext>();
    var shopDatabases = scope.ServiceProvider.GetRequiredService<ITenantDbFactory>();
    var provisioner = scope.ServiceProvider.GetRequiredService<TenantProvisioner>();

    // The master first, then every shop's database listed in it.
    await DatabaseStartup.MigrateMasterAsync(master);
    await DatabaseStartup.MigrateShopsAsync(master, shopDatabases, app.Logger);

    if (app.Environment.IsDevelopment())
    {
        // Super Admin + the three demo shops (Micro, Small, Enterprise), each in its own database, with
        // branches, subscriptions and staff. Development only: their passwords are public (see DbSeeder).
        var shops = await DbSeeder.SeedAsync(master, provisioner, shopDatabases);

        foreach (var shop in shops)
        {
            // This shop's own database: everything below is written there.
            await using var db = shopDatabases.Open(shop.TenantId, shop.Tier, shop.MainBranchId);

            // Products, customers and a year of sales for the analytics (only if the shop has few sales).
            await DemoDataSeeder.SeedAsync(db, shop.Tier, shop.BranchIds);

            // The starter reward catalog (only if the shop has no rewards yet).
            await LoyaltyRewardSeeder.SeedAsync(db);

            // Feedback & Inquiries, and Marketing Campaigns on plans that have them (only if the shop has none).
            // Sent campaigns go to whom the app's own audience rules pick.
            await EngagementSeeder.SeedAsync(db, master, shop.TenantId, shop.Tier, async (audience, channel) =>
                (await CampaignAudience.LoadAsync(db)).Filter(audience, channel).Select(m => m.CustomerId).ToList());
        }
    }
    else
    {
        // No demo data. The first Super Admin comes from configuration (SeedAdmin:Username / SeedAdmin:Password,
        // e.g. environment variables SeedAdmin__Username and SeedAdmin__Password); there is no built-in password.
        var (created, error) = await DbSeeder.EnsureSuperAdminAsync(
            master, app.Configuration["SeedAdmin:Username"], app.Configuration["SeedAdmin:Password"]);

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
