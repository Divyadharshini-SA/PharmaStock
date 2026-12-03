using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using PharmaStock.Shared.Enums;

namespace PharmaStock.StockService.Data;

public class StockMedicineCatalog
{
    public int Id { get; set; }
    [Required, StringLength(150)]
    public string Name { get; set; } = string.Empty;
    [Required, StringLength(40)]
    public string Sku { get; set; } = string.Empty;
    public int ReorderLevel { get; set; } = 20;
    public int TargetStockLevel { get; set; } = 100;
    public int? PreferredSupplierId { get; set; }
    public string? PreferredSupplierName { get; set; }
}

public class BatchEntity
{
    public int Id { get; set; }
    public int MedicineId { get; set; }
    public StockMedicineCatalog? Medicine { get; set; }
    public int SupplierId { get; set; }
    [StringLength(150)]
    public string SupplierName { get; set; } = string.Empty;
    [Required, StringLength(60)]
    public string BatchNumber { get; set; } = string.Empty;
    public DateOnly ManufacturingDate { get; set; }
    public DateOnly ExpiryDate { get; set; }
    [Column(TypeName = "decimal(18,2)")]
    public decimal PurchasePrice { get; set; }
    [Column(TypeName = "decimal(18,2)")]
    public decimal SellingPrice { get; set; }
    public int InitialQuantity { get; set; }
    public int AvailableQuantity { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class StockMovementEntity
{
    public int Id { get; set; }
    public int MedicineId { get; set; }
    public int? BatchId { get; set; }
    public StockMovementType MovementType { get; set; }
    public int QuantityDelta { get; set; }
    public int QuantityAfter { get; set; }
    [StringLength(80)]
    public string? ReferenceNumber { get; set; }
    [StringLength(300)]
    public string? Notes { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class StockDbContext : DbContext
{
    public StockDbContext(DbContextOptions<StockDbContext> options) : base(options) { }

    public DbSet<StockMedicineCatalog> MedicineCatalog => Set<StockMedicineCatalog>();
    public DbSet<BatchEntity> Batches => Set<BatchEntity>();
    public DbSet<StockMovementEntity> StockMovements => Set<StockMovementEntity>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateOnly>()
            .HaveConversion<DateOnlyToDateTimeConverter>()
            .HaveColumnType("date");
    }

    private sealed class DateOnlyToDateTimeConverter : ValueConverter<DateOnly, DateTime>
    {
        public DateOnlyToDateTimeConverter()
            : base(d => d.ToDateTime(TimeOnly.MinValue), dt => DateOnly.FromDateTime(dt)) { }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<BatchEntity>(e =>
        {
            e.HasIndex(b => new { b.MedicineId, b.BatchNumber }).IsUnique();
            e.HasIndex(b => new { b.ExpiryDate, b.AvailableQuantity });
            e.Property(b => b.PurchasePrice).HasPrecision(18, 2);
            e.Property(b => b.SellingPrice).HasPrecision(18, 2);
        });
    }
}
