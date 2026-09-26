using CRMFlorafern.infrastructure.data;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();

builder.Services.AddDbContext<CrmDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("CrmDb")));

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<CrmDbContext>();
    await db.Database.MigrateAsync();
    await DbSeeder.SeedUsersAsync(db);

    // Creates products, ~48 customers and 250+ sales for the analytics (only if there are < 200 sales).
    await DemoDataSeeder.SeedAsync(db);

    // NEW: creates the starter reward catalog (only if the LoyaltyRewards table is empty).
    await LoyaltyRewardSeeder.SeedAsync(db);
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();

app.Run();
