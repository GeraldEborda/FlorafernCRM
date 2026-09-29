using System;
using System.Collections.Generic;
using System.Linq;
using CRMFlorafern.domain.Entities;
using CRMFlorafern.domain.Enums;
using CRMFlorafern.domain.Tenancy;
using CRMFlorafern.infrastructure.Security;
using CRMFlorafern.infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace CRMFlorafern.infrastructure.data;

/// <summary>
/// Creates the Super Admin and three demo shops, one per subscription tier, with their branches,
/// subscription history and staff accounts. Safe to run on every start-up: shops are matched by
/// Slug, branches by name and users by Username, and only what is missing is added.
///
///   Shop               Tier        Branches              Sign-in names
///   Florafern Flowers  Enterprise  Main, Lanang, Toril   owner, manager, florist, lanang.manager, toril.florist
///   Bloom Corner       Small       Main                  small.owner, small.manager, small.florist
///   Petal & Stem       Micro       Main                  micro.owner, micro.florist
///
/// "Florafern Flowers" is also the shop the AddMultiTenancy migration moves pre-existing data into.
///
/// Development only (see Program.cs): the passwords are public. The demo accounts can sign in straight
/// away (no forced password change, for demos). Outside development only EnsureSuperAdminAsync runs, and
/// that Super Admin must change the configured password at the first sign-in (MustChangePassword).
/// </summary>
public static class DbSeeder
{
    public const string MainBranchName = "Main Branch";

    /// <summary>A shop that is ready for demo data.</summary>
    public record SeededShop(int TenantId, SubscriptionTier Tier, int MainBranchId, IReadOnlyList<int> BranchIds);

    private record UserSeed(string First, string Last, string Username, UserRole Role, string Password, string? Branch = null);

    private record ShopSeed(
        string Slug, string Name, SubscriptionTier Tier, decimal MonthlyFee,
        string Email, string Phone, string Address,
        string[] Branches, UserSeed[] Users);

    private static readonly ShopSeed[] Shops =
    {
        new("florafern", "Florafern Flowers", SubscriptionTier.Enterprise, TierFeatures.DefaultMonthlyFee(SubscriptionTier.Enterprise),
            "hello@florafern.ph", "09171234567", "Matina, Davao City",
            new[] { MainBranchName, "Lanang Branch", "Toril Branch" },
            new[]
            {
                new UserSeed("Elena", "Reyes", "owner", UserRole.Owner, "Owner@123"),
                new UserSeed("Ramon", "Cruz", "manager", UserRole.Manager, "Manager@123"),
                new UserSeed("Carla", "Mendoza", "florist", UserRole.Florist, "Florist@123"),
                new UserSeed("Joel", "Santos", "lanang.manager", UserRole.Manager, "Manager@123", "Lanang Branch"),
                new UserSeed("Mia", "Villanueva", "toril.florist", UserRole.Florist, "Florist@123", "Toril Branch")
            }),

        new("bloom-corner", "Bloom Corner", SubscriptionTier.Small, TierFeatures.DefaultMonthlyFee(SubscriptionTier.Small),
            "bloomcorner@email.com", "09181234567", "Bajada, Davao City",
            new[] { MainBranchName },
            new[]
            {
                new UserSeed("Grace", "Tan", "small.owner", UserRole.Owner, "Owner@123"),
                new UserSeed("Paolo", "Lim", "small.manager", UserRole.Manager, "Manager@123"),
                new UserSeed("Rica", "Flores", "small.florist", UserRole.Florist, "Florist@123")
            }),

        new("petal-stem", "Petal & Stem", SubscriptionTier.Micro, TierFeatures.DefaultMonthlyFee(SubscriptionTier.Micro),
            "petalandstem@email.com", "09191234567", "Toril, Davao City",
            new[] { MainBranchName },
            new[]
            {
                new UserSeed("Lorna", "Aquino", "micro.owner", UserRole.Owner, "Owner@123"),
                new UserSeed("Ben", "Ocampo", "micro.florist", UserRole.Florist, "Florist@123")
            })
    };

    public static async Task<List<SeededShop>> SeedAsync(CrmDbContext db, ITenantContext tenantContext)
    {
        await SeedSuperAdminAsync(db);

        var result = new List<SeededShop>();

        foreach (var shop in Shops)
        {
            var tenant = await db.Tenants.FirstOrDefaultAsync(t => t.Slug == shop.Slug);

            if (tenant == null)
            {
                tenant = new Tenant
                {
                    Name = shop.Name,
                    Slug = shop.Slug,
                    Tier = shop.Tier,
                    IsActive = true,
                    ContactEmail = shop.Email,
                    ContactNumber = shop.Phone,
                    Address = shop.Address,
                    CreatedAt = DateTime.UtcNow.AddMonths(-14)
                };

                db.Tenants.Add(tenant);
                await db.SaveChangesAsync();
            }

            // From here on, queries only see this shop's rows.
            tenantContext.SetTenant(tenant.TenantId, tenant.Tier, branchId: null);

            var branches = await SeedBranchesAsync(db, tenant, shop);
            await SeedSubscriptionsAsync(db, tenant, shop);
            await SeedUsersAsync(db, tenant, shop, branches);

            int mainBranchId = branches.Single(b => b.IsMain).BranchId;
            result.Add(new SeededShop(
                tenant.TenantId, tenant.Tier, mainBranchId,
                branches.Where(b => b.IsActive).Select(b => b.BranchId).ToList()));
        }

        tenantContext.Clear();
        return result;
    }

    private static async Task SeedSuperAdminAsync(CrmDbContext db)
    {
        if (await db.Users.AnyAsync(u => u.Username == "superadmin"))
            return;

        db.Users.Add(NewUser(
            new UserSeed("System", "Administrator", "superadmin", UserRole.SuperAdmin, "Admin@123"),
            email: "superadmin@florafern.ph", tenantId: null, branchId: null));

        await db.SaveChangesAsync();
    }

    private static async Task<List<Branch>> SeedBranchesAsync(CrmDbContext db, Tenant tenant, ShopSeed shop)
    {
        var existing = await db.Branches.ToListAsync();

        for (int i = 0; i < shop.Branches.Length; i++)
        {
            if (existing.Any(b => b.Name == shop.Branches[i]))
                continue;

            var branch = new Branch
            {
                TenantId = tenant.TenantId,
                Name = shop.Branches[i],
                Address = shop.Address,
                ContactNumber = shop.Phone,
                IsMain = i == 0 && !existing.Any(b => b.IsMain),
                IsActive = true,
                CreatedAt = tenant.CreatedAt
            };

            db.Branches.Add(branch);
            existing.Add(branch);
        }

        await db.SaveChangesAsync();
        return existing;
    }

    /// <summary>A short history per shop, so the Super Admin's Subscriptions screen has something to show.</summary>
    private static async Task SeedSubscriptionsAsync(CrmDbContext db, Tenant tenant, ShopSeed shop)
    {
        if (await db.Subscriptions.AnyAsync())
            return;

        DateTime today = DateTime.UtcNow.Date;
        DateTime currentStart = today.AddMonths(-2);

        // Small and Enterprise shops started one tier lower and upgraded two months ago.
        if (shop.Tier != SubscriptionTier.Micro)
        {
            var previousTier = shop.Tier - 1;

            db.Subscriptions.Add(new Subscription
            {
                TenantId = tenant.TenantId,
                Tier = previousTier,
                StartDate = today.AddMonths(-14),
                EndDate = currentStart,
                MonthlyFee = TierFeatures.DefaultMonthlyFee(previousTier),
                Status = "Expired",
                Notes = $"Upgraded to {shop.Tier}."
            });
        }
        else
        {
            currentStart = today.AddMonths(-14);
        }

        db.Subscriptions.Add(new Subscription
        {
            TenantId = tenant.TenantId,
            Tier = shop.Tier,
            StartDate = currentStart,
            EndDate = today.AddMonths(10),
            MonthlyFee = shop.MonthlyFee,
            Status = "Active"
        });

        await db.SaveChangesAsync();
    }

    private static async Task SeedUsersAsync(CrmDbContext db, Tenant tenant, ShopSeed shop, List<Branch> branches)
    {
        var usernames = shop.Users.Select(u => u.Username).ToList();
        var existing = await db.Users
            .Where(u => usernames.Contains(u.Username))
            .Select(u => u.Username)
            .ToListAsync();

        foreach (var seed in shop.Users.Where(u => !existing.Contains(u.Username)))
        {
            int? branchId = seed.Branch == null ? null : branches.Single(b => b.Name == seed.Branch).BranchId;
            string email = $"{seed.First}.{seed.Last}@{shop.Slug}.ph".ToLowerInvariant();

            db.Users.Add(NewUser(seed, email, tenant.TenantId, branchId));
        }

        await db.SaveChangesAsync();
    }

    private static User NewUser(UserSeed seed, string email, int? tenantId, int? branchId, bool mustChangePassword = false)
    {
        var (hash, salt) = PasswordHasher.Hash(seed.Password);

        return new User
        {
            FirstName = seed.First,
            LastName = seed.Last,
            Username = seed.Username,
            Email = email,
            Role = seed.Role,
            TenantId = tenantId,
            BranchId = branchId,
            PasswordHash = hash,
            PasswordSalt = salt,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            MustChangePassword = mustChangePassword
        };
    }

    /// <summary>
    /// Outside development: creates the Super Admin from configuration when there is none yet.
    /// Created = true when one was added; Error = why none could be added (null when one already exists
    /// or was just created). Never uses a built-in password.
    /// </summary>
    public static async Task<(bool Created, string? Error)> EnsureSuperAdminAsync(CrmDbContext db, string? username, string? password)
    {
        if (await db.Users.AnyAsync(u => u.Role == UserRole.SuperAdmin))
            return (false, null);

        username = (username ?? string.Empty).Trim();

        if (username.Length == 0 || string.IsNullOrEmpty(password))
        {
            return (false,
                "There is no Super Admin account, and SeedAdmin:Username / SeedAdmin:Password are not set. " +
                "Set them in appsettings or as environment variables (SeedAdmin__Username, SeedAdmin__Password) " +
                "and restart the API to create one.");
        }

        if (username.Length < 3 || username.Length > 100 || username.Any(char.IsWhiteSpace))
            return (false, "SeedAdmin:Username must be 3-100 characters with no spaces. No Super Admin was created.");

        if (password.Length < 8)
            return (false, "SeedAdmin:Password must be at least 8 characters. No Super Admin was created.");

        if (await db.Users.AnyAsync(u => u.Username == username))
            return (false, $"SeedAdmin:Username \"{username}\" is already used by another account. No Super Admin was created.");

        // The password came from configuration: it must be changed at the first sign-in.
        db.Users.Add(NewUser(
            new UserSeed("System", "Administrator", username, UserRole.SuperAdmin, password),
            email: string.Empty, tenantId: null, branchId: null, mustChangePassword: true));

        await db.SaveChangesAsync();
        return (true, null);
    }
}
