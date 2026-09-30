using CRMFlorafern.domain.Entities;
using CRMFlorafern.infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace CRMFlorafern.infrastructure.data
{
    public class CrmDbContext : DbContext
    {
        private readonly ITenantContext _tenant;

        public CrmDbContext(DbContextOptions<CrmDbContext> options, ITenantContext tenant)
            : base(options)
        {
            _tenant = tenant;
        }

        /// <summary>
        /// Used by the global query filters. It must be a member of the context (not a captured local)
        /// so EF reads it again for every query instead of baking in the value from the first one.
        /// </summary>
        private int? CurrentTenantId => _tenant.TenantId;

        public DbSet<Tenant> Tenants => Set<Tenant>();
        public DbSet<Branch> Branches => Set<Branch>();
        public DbSet<Subscription> Subscriptions => Set<Subscription>();
        public DbSet<Customer> Customers => Set<Customer>();
        public DbSet<CustomerPreference> CustomerPreferences => Set<CustomerPreference>();
        public DbSet<CustomerOccasion> CustomerOccasions => Set<CustomerOccasion>();
        public DbSet<Product> Products => Set<Product>();
        public DbSet<SalesTransaction> SalesTransactions => Set<SalesTransaction>();
        public DbSet<SalesDetail> SalesDetails => Set<SalesDetail>();
        public DbSet<User> Users => Set<User>();
        public DbSet<Notification> Notifications => Set<Notification>();
        public DbSet<CreditPayment> CreditPayments => Set<CreditPayment>();
        public DbSet<LoyaltyReward> LoyaltyRewards => Set<LoyaltyReward>();
        public DbSet<RewardRedemption> RewardRedemptions => Set<RewardRedemption>();
        public DbSet<CustomerFeedback> CustomerFeedbacks => Set<CustomerFeedback>();
        public DbSet<MarketingCampaign> MarketingCampaigns => Set<MarketingCampaign>();
        public DbSet<CampaignRecipient> CampaignRecipients => Set<CampaignRecipient>();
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

            // BRANCH
            builder.Entity<Branch>(e =>
            {
                e.HasKey(b => b.BranchId);
                e.Property(b => b.Name).IsRequired().HasMaxLength(100);
                e.Property(b => b.Address).HasMaxLength(300);
                e.Property(b => b.ContactNumber).HasMaxLength(30);
                e.HasIndex(b => new { b.TenantId, b.Name }).IsUnique();

                e.HasOne(b => b.Tenant)
                    .WithMany(t => t.Branches)
                    .HasForeignKey(b => b.TenantId)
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

                // Users are not tenant-filtered: sign-in has to find a user before the shop is known.
                e.HasOne(u => u.Tenant)
                    .WithMany(t => t.Users)
                    .HasForeignKey(u => u.TenantId)
                    .OnDelete(DeleteBehavior.Restrict);

                e.HasOne(u => u.Branch)
                    .WithMany()
                    .HasForeignKey(u => u.BranchId)
                    .OnDelete(DeleteBehavior.Restrict);
            });


            // CUSTOMER
            builder.Entity<Customer>(entity =>
            {
                entity.HasKey(x => x.CustomerId);

                entity.Property(x => x.FirstName)
                    .HasMaxLength(100)
                    .IsRequired();

                entity.Property(x => x.LastName)
                    .HasMaxLength(100)
                    .IsRequired();

                entity.Property(x => x.ContactNumber)
                    .HasMaxLength(30);

                entity.Property(x => x.Email)
                    .HasMaxLength(150);

                entity.Property(x => x.Address)
                    .HasMaxLength(300);

                entity.Property(x => x.OutstandingBalance)
                    .HasPrecision(18, 2);

                entity.HasOne(x => x.Preference)
                    .WithOne(x => x.Customer)
                    .HasForeignKey<CustomerPreference>(x => x.CustomerId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasMany(x => x.Occasions)
                    .WithOne(x => x.Customer)
                    .HasForeignKey(x => x.CustomerId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasMany(x => x.SalesTransactions)
                    .WithOne(x => x.Customer)
                    .HasForeignKey(x => x.CustomerId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            builder.Entity<CustomerPreference>(entity =>
            {
                entity.HasKey(x => x.CustomerPreferenceId);

                entity.Property(x => x.PreferredFlowerTypes)
                    .HasMaxLength(500);

                entity.Property(x => x.PreferredColors)
                    .HasMaxLength(300);

                entity.Property(x => x.ArrangementPreferences)
                    .HasMaxLength(500);

                entity.Property(x => x.Notes)
                    .HasMaxLength(1000);

                entity.HasIndex(x => x.CustomerId)
                    .IsUnique();
            });

            builder.Entity<CustomerOccasion>(entity =>
            {
                entity.HasKey(x => x.CustomerOccasionId);

                entity.Property(x => x.OccasionType)
                    .HasMaxLength(50)
                    .IsRequired();

                entity.Property(x => x.PersonAssociated)
                    .HasMaxLength(150);
            });

            // PRODUCT
            builder.Entity<Product>(entity =>
            {
                entity.HasKey(x => x.ProductId);

                entity.Property(x => x.ProductCode)
                    .HasMaxLength(50)
                    .IsRequired();

                entity.Property(x => x.ProductName)
                    .HasMaxLength(200)
                    .IsRequired();

                entity.Property(x => x.UnitPrice)
                    .HasPrecision(18, 2);

                // Codes only need to be unique within a shop.
                entity.HasIndex(x => new { x.TenantId, x.ProductCode })
                    .IsUnique();
            });

            // SALES TRANSACTION
            builder.Entity<SalesTransaction>(entity =>
            {
                entity.HasKey(x => x.SalesTransactionId);

                entity.Property(x => x.Subtotal)
                    .HasPrecision(18, 2);

                entity.Property(x => x.Discount)
                    .HasPrecision(18, 2);

                entity.Property(x => x.TotalAmount)
                    .HasPrecision(18, 2);

                entity.Property(x => x.AmountPaid)
                    .HasPrecision(18, 2);

                entity.Property(x => x.RemainingBalance)
                    .HasPrecision(18, 2);

                entity.Property(x => x.PaymentStatus)
                    .HasMaxLength(30)
                    .IsRequired();

                entity.Property(x => x.ManualDiscount)
                    .HasPrecision(18, 2);

                entity.Property(x => x.DiscountCode)
                    .HasMaxLength(30);

                entity.Property(x => x.DiscountReason)
                    .HasMaxLength(200);

                // Existing rows become "Completed" through the column default.
                entity.Property(x => x.Status)
                    .HasMaxLength(20)
                    .IsRequired()
                    .HasDefaultValue(SaleStatus.Completed);

                entity.Property(x => x.VoidReason)
                    .HasMaxLength(200);

                entity.Ignore(x => x.IsVoided);

                // The link to Customer is configured once, on Customer (HasMany SalesTransactions).
                // Configuring it here as well with .WithMany() made EF treat it as a second relationship
                // and add an unused shadow column, CustomerId1.

                entity.HasMany(x => x.SalesDetails)
                    .WithOne(x => x.SalesTransaction)
                    .HasForeignKey(x => x.SalesTransactionId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(x => x.Branch)
                    .WithMany()
                    .HasForeignKey(x => x.BranchId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // SALES DETAIL
            builder.Entity<SalesDetail>(entity =>
            {
                entity.HasKey(x => x.SalesDetailId);

                entity.Property(x => x.UnitPrice)
                    .HasPrecision(18, 2);

                entity.Property(x => x.Discount)
                    .HasPrecision(18, 2);

                entity.Property(x => x.Subtotal)
                    .HasPrecision(18, 2);

                entity.HasOne(x => x.Product)
                    .WithMany()
                    .HasForeignKey(x => x.ProductId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // NOTIFICATIONS
            builder.Entity<Notification>(entity =>
            {
                entity.HasKey(x => x.NotificationId);

                entity.Property(x => x.Type).HasMaxLength(30).IsRequired();
                entity.Property(x => x.Title).HasMaxLength(150).IsRequired();
                entity.Property(x => x.Message).HasMaxLength(600).IsRequired();
                entity.Property(x => x.Status).HasMaxLength(20).IsRequired();
                entity.Property(x => x.DedupeKey).HasMaxLength(100);

                // One notification per event per shop, even when two requests sync at the same moment.
                entity.HasIndex(x => new { x.TenantId, x.DedupeKey })
                    .IsUnique()
                    .HasFilter("[DedupeKey] IS NOT NULL");
            });


            // CREDIT PAYMENTS
            builder.Entity<CreditPayment>(entity =>
            {
                entity.HasKey(x => x.CreditPaymentId);

                entity.Property(x => x.Kind).HasMaxLength(20).IsRequired();
                entity.Property(x => x.Amount).HasPrecision(18, 2);
                entity.Property(x => x.BalanceBefore).HasPrecision(18, 2);
                entity.Property(x => x.BalanceAfter).HasPrecision(18, 2);
                entity.Property(x => x.Note).HasMaxLength(300);
                entity.Property(x => x.PaymentMethod).HasMaxLength(30);

                entity.HasOne(x => x.Customer)
                    .WithMany()
                    .HasForeignKey(x => x.CustomerId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.Branch)
                    .WithMany()
                    .HasForeignKey(x => x.BranchId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // LOYALTY REWARDS
            builder.Entity<LoyaltyReward>(entity =>
            {
                entity.HasKey(x => x.LoyaltyRewardId);

                entity.Property(x => x.Name).HasMaxLength(150).IsRequired();
                entity.Property(x => x.Description).HasMaxLength(400);
            });

            // REWARD REDEMPTIONS (loyalty rewards claimed by customers)
            builder.Entity<RewardRedemption>(entity =>
            {
                entity.HasKey(x => x.RewardRedemptionId);

                entity.Property(x => x.RewardName).HasMaxLength(150).IsRequired();

                entity.HasOne(x => x.Customer)
                    .WithMany()
                    .HasForeignKey(x => x.CustomerId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.LoyaltyReward)
                    .WithMany()
                    .HasForeignKey(x => x.LoyaltyRewardId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(x => new { x.TenantId, x.CustomerId });
            });

            // CUSTOMER FEEDBACK (Inquiries / Complaints / Feedback)
            builder.Entity<CustomerFeedback>(entity =>
            {
                entity.HasKey(x => x.FeedbackId);

                entity.Property(x => x.Type).HasMaxLength(20).IsRequired();
                entity.Property(x => x.Subject).HasMaxLength(150).IsRequired();
                entity.Property(x => x.Message).HasMaxLength(1000).IsRequired();
                entity.Property(x => x.ContactName).HasMaxLength(150).IsRequired();
                entity.Property(x => x.ContactNumber).HasMaxLength(30);
                entity.Property(x => x.Status).HasMaxLength(20).IsRequired();
                entity.Property(x => x.Resolution).HasMaxLength(1000);

                entity.HasOne(x => x.Customer)
                    .WithMany()
                    .HasForeignKey(x => x.CustomerId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            // MARKETING CAMPAIGNS
            builder.Entity<MarketingCampaign>(entity =>
            {
                entity.HasKey(x => x.CampaignId);

                entity.Property(x => x.Name).HasMaxLength(150).IsRequired();
                entity.Property(x => x.Message).HasMaxLength(1000).IsRequired();
                entity.Property(x => x.Channel).HasMaxLength(20).IsRequired();
                entity.Property(x => x.Audience).HasMaxLength(50).IsRequired();
                entity.Property(x => x.Status).HasMaxLength(20).IsRequired();

                entity.HasMany(x => x.Recipients)
                    .WithOne(x => x.Campaign)
                    .HasForeignKey(x => x.CampaignId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            builder.Entity<CampaignRecipient>(entity =>
            {
                entity.HasKey(x => x.CampaignRecipientId);

                entity.Property(x => x.Email).HasMaxLength(200);
                entity.Property(x => x.DeliveryStatus).HasMaxLength(20);
                entity.Property(x => x.Error).HasMaxLength(300);

                // Deleting a customer removes them from campaign history instead of blocking the delete.
                entity.HasOne(x => x.Customer)
                    .WithMany()
                    .HasForeignKey(x => x.CustomerId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // AUDIT LOG (not tenant-filtered: TenantId is null for platform-wide entries)
            builder.Entity<AuditLog>(entity =>
            {
                entity.HasKey(x => x.AuditLogId);

                entity.Property(x => x.UserName).HasMaxLength(150).IsRequired();
                entity.Property(x => x.Role).HasMaxLength(20).IsRequired();
                entity.Property(x => x.Action).HasMaxLength(50).IsRequired();
                entity.Property(x => x.EntityType).HasMaxLength(50);
                entity.Property(x => x.Details).HasMaxLength(500).IsRequired();

                entity.HasOne<Tenant>()
                    .WithMany()
                    .HasForeignKey(x => x.TenantId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(x => new { x.TenantId, x.CreatedAt });
                entity.HasIndex(x => x.CreatedAt);
            });

            // MULTI-TENANCY: every shop-owned table gets a TenantId foreign key and a filter,
            // so each query only sees the signed-in shop's rows. The Super Admin's cross-shop
            // screens opt out with IgnoreQueryFilters().
            ConfigureTenantOwned<Branch>(builder, hasTenantNavigation: true);
            ConfigureTenantOwned<Subscription>(builder, hasTenantNavigation: true);
            ConfigureTenantOwned<Customer>(builder);
            ConfigureTenantOwned<CustomerPreference>(builder);
            ConfigureTenantOwned<CustomerOccasion>(builder);
            ConfigureTenantOwned<Product>(builder);
            ConfigureTenantOwned<SalesTransaction>(builder);
            ConfigureTenantOwned<SalesDetail>(builder);
            ConfigureTenantOwned<CreditPayment>(builder);
            ConfigureTenantOwned<LoyaltyReward>(builder);
            ConfigureTenantOwned<RewardRedemption>(builder);
            ConfigureTenantOwned<CustomerFeedback>(builder);
            ConfigureTenantOwned<Notification>(builder);
            ConfigureTenantOwned<MarketingCampaign>(builder);
            ConfigureTenantOwned<CampaignRecipient>(builder);
        }

        private void ConfigureTenantOwned<T>(ModelBuilder builder, bool hasTenantNavigation = false)
            where T : class, ITenantOwned
        {
            var entity = builder.Entity<T>();

            // Branch and Subscription configure their FK (with navigation) above.
            if (!hasTenantNavigation)
            {
                entity.HasOne<Tenant>()
                    .WithMany()
                    .HasForeignKey(x => x.TenantId)
                    .OnDelete(DeleteBehavior.Restrict);
            }

            entity.HasQueryFilter(x => x.TenantId == CurrentTenantId);
        }

        // =========================================================
        // Stamp TenantId / BranchId on new rows
        // =========================================================

        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            StampNewRows();
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }

        public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
        {
            StampNewRows();
            return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }

        /// <summary>
        /// Fills in TenantId (and BranchId on sales and payments) for rows being added, so controllers
        /// never have to. A value that was set explicitly (e.g. by the Super Admin or a seeder) is kept.
        /// </summary>
        private void StampNewRows()
        {
            foreach (var entry in ChangeTracker.Entries())
            {
                if (entry.State != EntityState.Added)
                    continue;

                if (entry.Entity is ITenantOwned owned && owned.TenantId == 0)
                {
                    owned.TenantId = _tenant.TenantId ?? throw new InvalidOperationException(
                        $"Cannot save a new {entry.Entity.GetType().Name}: no shop (tenant) is selected.");
                }

                switch (entry.Entity)
                {
                    case SalesTransaction sale when sale.BranchId == 0:
                        sale.BranchId = RequireBranch(nameof(SalesTransaction));
                        break;

                    case CreditPayment payment when payment.BranchId == 0:
                        payment.BranchId = RequireBranch(nameof(CreditPayment));
                        break;
                }
            }
        }

        private int RequireBranch(string entityName) =>
            _tenant.BranchId ?? throw new InvalidOperationException(
                $"Cannot save a new {entityName}: no branch is selected.");
    }
}