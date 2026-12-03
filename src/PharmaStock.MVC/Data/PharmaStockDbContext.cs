using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using PharmaStock.MVC.Models.Entities;

namespace PharmaStock.MVC.Data;

/// <summary>
/// Primary SQL Server EF Core Code First DbContext for PharmaStock.MVC.
/// </summary>
public class PharmaStockDbContext : IdentityDbContext<ApplicationUser>
{
    public PharmaStockDbContext(DbContextOptions<PharmaStockDbContext> options)
        : base(options)
    {
    }

    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Medicine> Medicines => Set<Medicine>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<MedicineSupplier> MedicineSuppliers => Set<MedicineSupplier>();
    public DbSet<Batch> Batches => Set<Batch>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<Sale> Sales => Set<Sale>();
    public DbSet<SaleItem> SaleItems => Set<SaleItem>();
    public DbSet<PurchaseOrder> PurchaseOrders => Set<PurchaseOrder>();
    public DbSet<PurchaseOrderItem> PurchaseOrderItems => Set<PurchaseOrderItem>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // MySql.Data.MySqlClient returns DATE columns as System.DateTime; convert seamlessly to DateOnly.
        configurationBuilder.Properties<DateOnly>()
            .HaveConversion<DateOnlyToDateTimeConverter>()
            .HaveColumnType("date");

        configurationBuilder.Properties<DateOnly?>()
            .HaveConversion<NullableDateOnlyToDateTimeConverter>()
            .HaveColumnType("date");
    }

    private sealed class DateOnlyToDateTimeConverter : ValueConverter<DateOnly, DateTime>
    {
        public DateOnlyToDateTimeConverter()
            : base(d => d.ToDateTime(TimeOnly.MinValue), dt => DateOnly.FromDateTime(dt)) { }
    }

    private sealed class NullableDateOnlyToDateTimeConverter : ValueConverter<DateOnly?, DateTime?>
    {
        public NullableDateOnlyToDateTimeConverter()
            : base(
                d => d.HasValue ? d.Value.ToDateTime(TimeOnly.MinValue) : null,
                dt => dt.HasValue ? DateOnly.FromDateTime(dt.Value) : null) { }
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Keep ASP.NET Identity key/index columns well within MySQL 8.0 InnoDB utf8mb4 index limits
        builder.Entity<ApplicationUser>(e =>
        {
            e.Property(u => u.Id).HasMaxLength(128);
            e.Property(u => u.NormalizedUserName).HasMaxLength(191);
            e.Property(u => u.NormalizedEmail).HasMaxLength(191);
        });
        builder.Entity<Microsoft.AspNetCore.Identity.IdentityRole>(e =>
        {
            e.Property(r => r.Id).HasMaxLength(128);
            e.Property(r => r.NormalizedName).HasMaxLength(191);
        });
        builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserLogin<string>>(e =>
        {
            e.Property(l => l.LoginProvider).HasMaxLength(128);
            e.Property(l => l.ProviderKey).HasMaxLength(128);
        });
        builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserToken<string>>(e =>
        {
            e.Property(t => t.LoginProvider).HasMaxLength(128);
            e.Property(t => t.Name).HasMaxLength(128);
        });

        builder.Entity<Category>(entity =>
        {
            entity.HasIndex(c => c.Name).IsUnique();
        });

        builder.Entity<Medicine>(entity =>
        {
            entity.HasIndex(m => m.Sku).IsUnique();
            entity.HasIndex(m => m.Name);
            entity.HasIndex(m => m.GenericName);
            entity.Property(m => m.UnitPrice).HasPrecision(18, 2);

            entity.HasOne(m => m.Category)
                  .WithMany(c => c.Medicines)
                  .HasForeignKey(m => m.CategoryId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Supplier>(entity =>
        {
            entity.HasIndex(s => s.Email).IsUnique();
        });

        builder.Entity<MedicineSupplier>(entity =>
        {
            entity.HasKey(ms => new { ms.MedicineId, ms.SupplierId });
            entity.Property(ms => ms.UnitSupplyPrice).HasPrecision(18, 2);

            entity.HasOne(ms => ms.Medicine)
                  .WithMany(m => m.MedicineSuppliers)
                  .HasForeignKey(ms => ms.MedicineId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(ms => ms.Supplier)
                  .WithMany(s => s.MedicineSuppliers)
                  .HasForeignKey(ms => ms.SupplierId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Batch>(entity =>
        {
            // Prevent duplicate batch numbers for the same medicine
            entity.HasIndex(b => new { b.MedicineId, b.BatchNumber }).IsUnique();
            // Speed up FEFO and near-expiry queries
            entity.HasIndex(b => new { b.ExpiryDate, b.AvailableQuantity });

            entity.Property(b => b.PurchasePrice).HasPrecision(18, 2);
            entity.Property(b => b.SellingPrice).HasPrecision(18, 2);

            entity.HasOne(b => b.Medicine)
                  .WithMany(m => m.Batches)
                  .HasForeignKey(b => b.MedicineId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(b => b.Supplier)
                  .WithMany(s => s.Batches)
                  .HasForeignKey(b => b.SupplierId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<StockMovement>(entity =>
        {
            entity.HasIndex(sm => sm.CreatedAtUtc);

            entity.HasOne(sm => sm.Medicine)
                  .WithMany(m => m.StockMovements)
                  .HasForeignKey(sm => sm.MedicineId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(sm => sm.Batch)
                  .WithMany(b => b.StockMovements)
                  .HasForeignKey(sm => sm.BatchId)
                  .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<Sale>(entity =>
        {
            entity.HasIndex(s => s.InvoiceNumber).IsUnique();
            entity.Property(s => s.TotalAmount).HasPrecision(18, 2);
        });

        builder.Entity<SaleItem>(entity =>
        {
            entity.Property(si => si.UnitPrice).HasPrecision(18, 2);
            entity.Property(si => si.LineTotal).HasPrecision(18, 2);

            entity.HasOne(si => si.Sale)
                  .WithMany(s => s.Items)
                  .HasForeignKey(si => si.SaleId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(si => si.Medicine)
                  .WithMany(m => m.SaleItems)
                  .HasForeignKey(si => si.MedicineId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(si => si.Batch)
                  .WithMany(b => b.SaleItems)
                  .HasForeignKey(si => si.BatchId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<PurchaseOrder>(entity =>
        {
            entity.HasIndex(po => po.OrderNumber).IsUnique();
            entity.Property(po => po.TotalAmount).HasPrecision(18, 2);

            entity.HasOne(po => po.Supplier)
                  .WithMany(s => s.PurchaseOrders)
                  .HasForeignKey(po => po.SupplierId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<PurchaseOrderItem>(entity =>
        {
            entity.Property(poi => poi.UnitCost).HasPrecision(18, 2);

            entity.HasOne(poi => poi.PurchaseOrder)
                  .WithMany(po => po.Items)
                  .HasForeignKey(poi => poi.PurchaseOrderId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(poi => poi.Medicine)
                  .WithMany(m => m.PurchaseOrderItems)
                  .HasForeignKey(poi => poi.MedicineId)
                  .OnDelete(DeleteBehavior.Restrict);
        });
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        foreach (var entry in ChangeTracker.Entries<AuditableEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAtUtc = now;
                entry.Entity.UpdatedAtUtc = now;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAtUtc = now;
            }
        }

        return base.SaveChangesAsync(cancellationToken);
    }
}
