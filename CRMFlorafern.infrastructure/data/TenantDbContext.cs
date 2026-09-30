using CRMFlorafern.domain.Entities;
using CRMFlorafern.infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CRMFlorafern.infrastructure.data
{
    /// <summary>
    /// One shop's own database ("FlorafernCRM_<shop code>"): its branches, customers, products, sales,
    /// payments, loyalty, feedback, campaigns, notifications and its own audit log. The shops, their
    /// subscriptions and all user accounts are in the master database (MasterDbContext).
    ///
    /// Which database: the one registered for the shop in ITenantContext. It is decided when the context
    /// is first used (after SessionAuth has selected the signed-in user's shop), never from anything the
    /// client sends, so a request of shop A cannot open shop B's database.
    ///
    /// The TenantId columns and query filters are kept although every row in a shop's database belongs
    /// to that shop: a second layer of protection should a row ever end up in the wrong database.
    /// </summary>
    public class TenantDbContext : DbContext
    {
        private readonly ITenantContext _tenant;
        private readonly ITenantConnections? _connections;
        private readonly string? _connectionString;
        private readonly ILoggerFactory? _loggers;

        /// <summary>The database registered for the shop in <paramref name="tenant"/> (looked up when first used).</summary>
        public TenantDbContext(ITenantContext tenant, ITenantConnections connections, ILoggerFactory? loggers = null)
        {
            _tenant = tenant;
            _connections = connections;
            _loggers = loggers;
        }

        /// <summary>A database given by its connection string (creating a shop, design-time tools).</summary>
        public TenantDbContext(ITenantContext tenant, string connectionString, ILoggerFactory? loggers = null)
        {
            _tenant = tenant;
            _connectionString = connectionString;
            _loggers = loggers;
        }

        protected override void OnConfiguring(DbContextOptionsBuilder options)
        {
            string connection = _connectionString ?? _connections!.For(
                _tenant.TenantId ?? throw new InvalidOperationException(
                    "No shop is selected, so there is no shop database to open. (The Super Admin reads shops through ITenantDbFactory.)"));

            options.UseSqlServer(connection);

            if (_loggers != null)
                options.UseLoggerFactory(_loggers);
        }

        /// <summary>
        /// Used by the global query filters. It must be a member of the context (not a captured local)
        /// so EF reads it again for every query instead of baking in the value from the first one.
        /// </summary>
        private int? CurrentTenantId => _tenant.TenantId;

        public DbSet<Branch> Branches => Set<Branch>();
        public DbSet<Customer> Customers => Set<Customer>();
        public DbSet<CustomerPreference> CustomerPreferences => Set<CustomerPreference>();
        public DbSet<CustomerOccasion> CustomerOccasions => Set<CustomerOccasion>();
        public DbSet<Product> Products => Set<Product>();
        public DbSet<SalesTransaction> SalesTransactions => Set<SalesTransaction>();
        public DbSet<SalesDetail> SalesDetails => Set<SalesDetail>();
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

            // BRANCH
            builder.Entity<Branch>(e =>
            {
                e.HasKey(b => b.BranchId);
                e.Property(b => b.Name).IsRequired().HasMaxLength(100);
                e.Property(b => b.Address).HasMaxLength(300);
                e.Property(b => b.ContactNumber).HasMaxLength(30);
                e.HasIndex(b => new { b.TenantId, b.Name }).IsUnique();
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

            // AUDIT LOG (this shop's own actions; the platform's are in the master database)
            builder.Entity<AuditLog>(entity =>
            {
                entity.HasKey(x => x.AuditLogId);

                entity.Property(x => x.UserName).HasMaxLength(150).IsRequired();
                entity.Property(x => x.Role).HasMaxLength(20).IsRequired();
                entity.Property(x => x.Action).HasMaxLength(50).IsRequired();
                entity.Property(x => x.EntityType).HasMaxLength(50);
                entity.Property(x => x.Details).HasMaxLength(500).IsRequired();

                entity.HasIndex(x => new { x.TenantId, x.CreatedAt });
                entity.HasIndex(x => x.CreatedAt);
            });

            // DEFENSE IN DEPTH: every table keeps its TenantId and a filter on it, so a query only ever
            // returns the current shop's rows even though the database holds one shop. (The Tenants table
            // itself is in the master database, so TenantId is a plain column here, not a foreign key.)
            ConfigureTenantOwned<Branch>(builder);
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

        private void ConfigureTenantOwned<T>(ModelBuilder builder)
            where T : class, ITenantOwned
        {
            builder.Entity<T>().HasQueryFilter(x => x.TenantId == CurrentTenantId);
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