using CRMFlorafern.domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CRMFlorafern.infrastructure.data
{
    /// <summary>
    /// The master database ("FlorafernCRM"): what the platform needs before it knows which shop a request is
    /// for, and what belongs to no single shop.
    ///
    ///   Tenants          the shops
    ///   Subscriptions    their plans and billing history
    ///   Users            every account (the Super Admin too), so sign-in works before the shop is known
    ///   TenantDatabases  which database holds each shop's data
    ///   AuditLogs        the platform's own actions (Super Admin: shops, plans, owner password resets,
    ///                    platform report exports) and sign-in attempts that belong to no shop
    ///
    /// Everything a shop owns (branches, customers, sales...) is in that shop's own database: TenantDbContext.
    /// Links from here into a shop's database (Users.BranchId) cannot be foreign keys; the API checks them.
    /// </summary>
    public class MasterDbContext : DbContext
    {
        public MasterDbContext(DbContextOptions<MasterDbContext> options)
            : base(options)
        {
        }

        public DbSet<Tenant> Tenants => Set<Tenant>();
        public DbSet<Subscription> Subscriptions => Set<Subscription>();
        public DbSet<User> Users => Set<User>();
        public DbSet<TenantDatabase> TenantDatabases => Set<TenantDatabase>();
        public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            // TENANT (a subscribed shop)
            builder.Entity<Tenant>(e =>
            {
                e.HasKey(t => t.TenantId);
                e.Property(t => t.Name).IsRequired().HasMaxLength(150);
                e.Property(t => t.Slug).IsRequired().HasMaxLength(60);
                e.Property(t => t.Tier).HasConversion<int>();
                e.Property(t => t.ContactEmail).HasMaxLength(200);
                e.Property(t => t.ContactNumber).HasMaxLength(30);
                e.Property(t => t.Address).HasMaxLength(300);
                e.HasIndex(t => t.Slug).IsUnique();
            });

            // TENANT DATABASE (one per shop)
            builder.Entity<TenantDatabase>(e =>
            {
                e.HasKey(d => d.TenantId);
                e.Property(d => d.TenantId).ValueGeneratedNever();
                e.Property(d => d.DatabaseName).IsRequired().HasMaxLength(128);
                e.Property(d => d.Status).IsRequired().HasMaxLength(20);
                e.HasIndex(d => d.DatabaseName).IsUnique();   // two shops never share a database

                e.HasOne(d => d.Tenant)
                    .WithOne(t => t.Database)
                    .HasForeignKey<TenantDatabase>(d => d.TenantId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // SUBSCRIPTION
            builder.Entity<Subscription>(e =>
            {
                e.HasKey(s => s.SubscriptionId);
                e.Property(s => s.Tier).HasConversion<int>();
                e.Property(s => s.MonthlyFee).HasPrecision(18, 2);
                e.Property(s => s.Status).IsRequired().HasMaxLength(20);
                e.Property(s => s.Notes).HasMaxLength(300);

                e.HasOne(s => s.Tenant)
                    .WithMany(t => t.Subscriptions)
                    .HasForeignKey(s => s.TenantId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // USER
            builder.Entity<User>(e =>
            {
                e.HasKey(u => u.UserId);
                e.Property(u => u.FirstName).IsRequired().HasMaxLength(100);
                e.Property(u => u.LastName).HasMaxLength(100);
                e.Property(u => u.Username).IsRequired().HasMaxLength(100);
                e.Property(u => u.Email).HasMaxLength(200);
                e.Property(u => u.ContactNumber).HasMaxLength(30);
                e.Property(u => u.TermsVersion).HasMaxLength(20);
                e.Property(u => u.PasswordHash).IsRequired();
                e.Property(u => u.PasswordSalt).IsRequired();
                e.Property(u => u.Role).HasConversion<int>();
                e.HasIndex(u => u.Username).IsUnique();   // usernames stay unique across all shops

                e.HasOne(u => u.Tenant)
                    .WithMany(t => t.Users)
                    .HasForeignKey(u => u.TenantId)
                    .OnDelete(DeleteBehavior.Restrict);

                // BranchId points into the shop's own database: no foreign key is possible.
                // StaffBranches.ResolveAsync checks the branch exists in that shop before it is assigned.
                e.HasIndex(u => new { u.TenantId, u.BranchId });
            });

            // AUDIT LOG (platform entries; each shop's own entries are in its database)
            builder.Entity<AuditLog>(entity =>
            {
                entity.HasKey(x => x.AuditLogId);

                entity.Property(x => x.UserName).HasMaxLength(150).IsRequired();
                entity.Property(x => x.Role).HasMaxLength(20).IsRequired();
                entity.Property(x => x.Action).HasMaxLength(50).IsRequired();
                entity.Property(x => x.EntityType).HasMaxLength(50);
                entity.Property(x => x.Details).HasMaxLength(500).IsRequired();

                // TenantId: the shop a Super Admin action concerned (null = none).
                entity.HasOne<Tenant>()
                    .WithMany()
                    .HasForeignKey(x => x.TenantId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(x => new { x.TenantId, x.CreatedAt });
                entity.HasIndex(x => x.CreatedAt);
            });
        }
    }
}
