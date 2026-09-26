using CRMFlorafern.domain.Entities;
using Microsoft.EntityFrameworkCore;
using System.Reflection.Emit;

namespace CRMFlorafern.infrastructure.data
{
    public class CrmDbContext : DbContext
    {
        public CrmDbContext(DbContextOptions<CrmDbContext> options)
            : base(options)
        {
        }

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
        public DbSet<CustomerFeedback> CustomerFeedbacks => Set<CustomerFeedback>();



        protected override void OnModelCreating(ModelBuilder builder)
        {   

            base.OnModelCreating(builder);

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
                e.HasIndex(u => u.Username).IsUnique();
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

                entity.HasIndex(x => x.ProductCode)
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

                entity.HasOne(x => x.Customer)
                    .WithMany()
                    .HasForeignKey(x => x.CustomerId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasMany(x => x.SalesDetails)
                    .WithOne(x => x.SalesTransaction)
                    .HasForeignKey(x => x.SalesTransactionId)
                    .OnDelete(DeleteBehavior.Cascade);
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

                entity.HasIndex(x => x.DedupeKey);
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

                entity.HasOne(x => x.Customer)
                    .WithMany()
                    .HasForeignKey(x => x.CustomerId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // LOYALTY REWARDS
            builder.Entity<LoyaltyReward>(entity =>
            {
                entity.HasKey(x => x.LoyaltyRewardId);

                entity.Property(x => x.Name).HasMaxLength(150).IsRequired();
                entity.Property(x => x.Description).HasMaxLength(400);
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



        }
    }
}