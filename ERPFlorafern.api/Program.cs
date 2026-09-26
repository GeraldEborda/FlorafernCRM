
using Microsoft.EntityFrameworkCore;
using CRMFlorafern.infrastructure.data;
using CRMFlorafern.infrastructure.services;
using CRMFlorafern.domain.Entities;

namespace CRMFlorafern.api
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // Add services to the container.
            builder.Services.AddControllers();
            // Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
            builder.Services.AddOpenApi();

            // Register DbContexts and tenant services
            builder.Services.AddDbContext<MasterCrmDbContext>(options =>
                options.UseSqlServer(builder.Configuration.GetConnectionString("MasterCrm")));

            builder.Services.AddScoped<ITenantDatabaseResolver, TenantDatabaseResolver>();
            builder.Services.AddScoped<ITenantDbContextFactory, TenantDbContextFactory>();

            var app = builder.Build();

            // Configure the HTTP request pipeline.
            if (app.Environment.IsDevelopment())
            {
                app.MapOpenApi();
            }

            app.UseHttpsRedirection();

            app.UseAuthorization();

            app.MapControllers();

            // Minimal API endpoints (per your procedure)
            app.MapPost("/companies", async (Company company, MasterCrmDbContext db) =>
            {
                db.Companies.Add(company);
                await db.SaveChangesAsync();
                return Results.Created($"/companies/{company.CompanyId}", company);
            });

            app.MapPost("/devices", async (Device device, MasterCrmDbContext db) =>
            {
                db.Devices.Add(device);
                await db.SaveChangesAsync();
                return Results.Created($"/devices/{device.DeviceId}", device);
            });

            app.MapPost("/company-databases", async (CompanyDatabase companyDatabase, MasterCrmDbContext db) =>
            {
                db.CompanyDatabases.Add(companyDatabase);
                await db.SaveChangesAsync();
                return Results.Created($"/company-databases/{companyDatabase.CompanyDatabaseId}", companyDatabase);
            });

            app.MapGet("/test-tenant/{companyId:int}", async (int companyId, ITenantDbContextFactory tenantFactory) =>
            {
                await using var tenantDb = await tenantFactory.CreateAsync(companyId);
                var productCount = await tenantDb.Products.CountAsync();
                return Results.Ok(new { companyId, productCount });
            });

            app.MapPost("/tenant/{companyId:int}/products", async (int companyId, Product product, ITenantDbContextFactory tenantFactory) =>
            {
                await using var tenantDb = await tenantFactory.CreateAsync(companyId);
                tenantDb.Products.Add(product);
                await tenantDb.SaveChangesAsync();
                return Results.Created($"/tenant/{companyId}/products/{product.ProductId}", product);
            });

            app.MapGet("/tenant/{companyId:int}/products", async (int companyId, ITenantDbContextFactory tenantFactory) =>
            {
                await using var tenantDb = await tenantFactory.CreateAsync(companyId);
                var products = await tenantDb.Products.AsNoTracking().OrderBy(x => x.ProductId).ToListAsync();
                return Results.Ok(products);
            });

            app.Run();
        }
    }
}
