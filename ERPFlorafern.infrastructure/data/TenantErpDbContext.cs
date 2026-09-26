using Microsoft.EntityFrameworkCore;
using CRMFlorafern.domain.Entities;

namespace CRMFlorafern.infrastructure.data
{
    public class TenantErpDbContext : DbContext
    {
        public DbSet<Product> Products => Set<Product>();

        public TenantErpDbContext(DbContextOptions<TenantErpDbContext> options) : base(options) { }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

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
        }
    }
}
