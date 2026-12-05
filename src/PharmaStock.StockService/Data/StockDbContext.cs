using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using MySql.Data.MySqlClient;
using PharmaStock.Shared.Enums;

namespace PharmaStock.StockService.Data;

public class StockMedicineCatalog
{
    [DatabaseGenerated(DatabaseGeneratedOption.None)]
    public int Id { get; set; }
    [Required, StringLength(150)]
    public string Name { get; set; } = string.Empty;
    [Required, StringLength(40)]
    public string Sku { get; set; } = string.Empty;
    public int ReorderLevel { get; set; } = 20;
    public int TargetStockLevel { get; set; } = 100;
    public int? PreferredSupplierId { get; set; }
    [StringLength(150)]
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

public static class StockDbInitializer
{
    public static async Task EnsureCreatedAndSeedAsync(
        IServiceProvider services, string connectionString, ILogger logger)
    {
        try
        {
            var csb = new MySqlConnectionStringBuilder(connectionString);
            var dbName = csb.Database;
            if (!string.IsNullOrWhiteSpace(dbName))
            {
                csb.Database = string.Empty;
                await using var conn = new MySqlConnection(csb.ConnectionString);
                await conn.OpenAsync();
                await using var cmd = conn.CreateCommand();
                cmd.CommandText = $"CREATE DATABASE IF NOT EXISTS `{dbName.Replace("`", "")}` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;";
                await cmd.ExecuteNonQueryAsync();
            }

            using var scope = services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<StockDbContext>();
            await db.Database.EnsureCreatedAsync();

            var catalogItems = new[]
            {
                new StockMedicineCatalog { Id = 1, Name = "Amoxicillin 500mg Capsules", Sku = "MED-AMX-500", ReorderLevel = 40, TargetStockLevel = 200, PreferredSupplierId = 1, PreferredSupplierName = "MedCore Pharmaceuticals Ltd" },
                new StockMedicineCatalog { Id = 2, Name = "Paracetamol 500mg Tablets", Sku = "MED-PCM-500", ReorderLevel = 50, TargetStockLevel = 250, PreferredSupplierId = 2, PreferredSupplierName = "GlobalHealth Distributors" },
                new StockMedicineCatalog { Id = 3, Name = "Atorvastatin 20mg Tablets", Sku = "MED-ATV-020", ReorderLevel = 30, TargetStockLevel = 150, PreferredSupplierId = 1, PreferredSupplierName = "MedCore Pharmaceuticals Ltd" },
                new StockMedicineCatalog { Id = 4, Name = "Metformin 850mg Tablets", Sku = "MED-MET-850", ReorderLevel = 35, TargetStockLevel = 180, PreferredSupplierId = 2, PreferredSupplierName = "GlobalHealth Distributors" },
                new StockMedicineCatalog { Id = 5, Name = "Azithromycin 250mg Tablets", Sku = "MED-AZM-250", ReorderLevel = 30, TargetStockLevel = 120, PreferredSupplierId = 3, PreferredSupplierName = "Apex BioSupply" },
                new StockMedicineCatalog { Id = 6, Name = "Omeprazole 20mg Capsules", Sku = "MED-OMP-020", ReorderLevel = 25, TargetStockLevel = 150, PreferredSupplierId = 4, PreferredSupplierName = "NovaMed Logistics" },
                new StockMedicineCatalog { Id = 7, Name = "Salbutamol 100mcg Inhaler", Sku = "MED-SAL-100", ReorderLevel = 15, TargetStockLevel = 80, PreferredSupplierId = 4, PreferredSupplierName = "NovaMed Logistics" },
                new StockMedicineCatalog { Id = 8, Name = "Cetirizine 10mg Tablets", Sku = "MED-CTZ-010", ReorderLevel = 25, TargetStockLevel = 150, PreferredSupplierId = 2, PreferredSupplierName = "GlobalHealth Distributors" },
                new StockMedicineCatalog { Id = 9, Name = "Losartan 50mg Tablets", Sku = "MED-LOS-050", ReorderLevel = 30, TargetStockLevel = 140, PreferredSupplierId = 1, PreferredSupplierName = "MedCore Pharmaceuticals Ltd" },
                new StockMedicineCatalog { Id = 10, Name = "Ciprofloxacin 500mg Tablets", Sku = "MED-CIP-500", ReorderLevel = 35, TargetStockLevel = 160, PreferredSupplierId = 3, PreferredSupplierName = "Apex BioSupply" },
                new StockMedicineCatalog { Id = 11, Name = "Ibuprofen 400mg Tablets", Sku = "MED-IBU-400", ReorderLevel = 60, TargetStockLevel = 300, PreferredSupplierId = 2, PreferredSupplierName = "GlobalHealth Distributors" },
                new StockMedicineCatalog { Id = 12, Name = "Amlodipine 5mg Tablets", Sku = "MED-AML-005", ReorderLevel = 40, TargetStockLevel = 180, PreferredSupplierId = 1, PreferredSupplierName = "MedCore Pharmaceuticals Ltd" },
                new StockMedicineCatalog { Id = 13, Name = "Insulin Glargine 100U/mL Pen", Sku = "MED-INS-100", ReorderLevel = 20, TargetStockLevel = 90, PreferredSupplierId = 5, PreferredSupplierName = "Vanguard Pharma Corp" },
                new StockMedicineCatalog { Id = 14, Name = "Pantoprazole 40mg Tablets", Sku = "MED-PAN-040", ReorderLevel = 30, TargetStockLevel = 150, PreferredSupplierId = 4, PreferredSupplierName = "NovaMed Logistics" },
                new StockMedicineCatalog { Id = 15, Name = "Montelukast 10mg Tablets", Sku = "MED-MNT-010", ReorderLevel = 25, TargetStockLevel = 120, PreferredSupplierId = 6, PreferredSupplierName = "Zenith Clinical Supply" },
                new StockMedicineCatalog { Id = 16, Name = "Hydrocortisone 1% Cream 30g", Sku = "MED-HYD-001", ReorderLevel = 20, TargetStockLevel = 100, PreferredSupplierId = 5, PreferredSupplierName = "Vanguard Pharma Corp" },
                new StockMedicineCatalog { Id = 17, Name = "Vitamin D3 2000 IU Softgels", Sku = "MED-VTD-002", ReorderLevel = 45, TargetStockLevel = 220, PreferredSupplierId = 6, PreferredSupplierName = "Zenith Clinical Supply" },
                new StockMedicineCatalog { Id = 18, Name = "Oseltamivir 75mg Capsules", Sku = "MED-OSL-075", ReorderLevel = 20, TargetStockLevel = 100, PreferredSupplierId = 3, PreferredSupplierName = "Apex BioSupply" },
                new StockMedicineCatalog { Id = 19, Name = "Moxifloxacin 0.5% Eye Drops", Sku = "MED-MOX-005", ReorderLevel = 15, TargetStockLevel = 75, PreferredSupplierId = 5, PreferredSupplierName = "Vanguard Pharma Corp" }
            };

            foreach (var item in catalogItems)
            {
                if (!await db.MedicineCatalog.AnyAsync(m => m.Id == item.Id))
                {
                    db.MedicineCatalog.Add(item);
                }
            }
            await db.SaveChangesAsync();

            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var batchesToSeed = new[]
            {
                new BatchEntity { MedicineId = 1, SupplierId = 1, SupplierName = "MedCore Pharmaceuticals Ltd", BatchNumber = "AMX-2026-01", ManufacturingDate = today.AddMonths(-11), ExpiryDate = today.AddDays(5), PurchasePrice = 8.50m, SellingPrice = 12.50m, InitialQuantity = 30, AvailableQuantity = 18 },
                new BatchEntity { MedicineId = 1, SupplierId = 1, SupplierName = "MedCore Pharmaceuticals Ltd", BatchNumber = "AMX-2026-02", ManufacturingDate = today.AddMonths(-2), ExpiryDate = today.AddMonths(14), PurchasePrice = 8.50m, SellingPrice = 12.50m, InitialQuantity = 100, AvailableQuantity = 90 },
                new BatchEntity { MedicineId = 2, SupplierId = 2, SupplierName = "GlobalHealth Distributors", BatchNumber = "PCM-2026-01", ManufacturingDate = today.AddMonths(-10), ExpiryDate = today.AddDays(18), PurchasePrice = 2.40m, SellingPrice = 4.20m, InitialQuantity = 40, AvailableQuantity = 25 },
                new BatchEntity { MedicineId = 3, SupplierId = 1, SupplierName = "MedCore Pharmaceuticals Ltd", BatchNumber = "ATV-2025-99", ManufacturingDate = today.AddMonths(-18), ExpiryDate = today.AddDays(-3), PurchasePrice = 12.00m, SellingPrice = 18.75m, InitialQuantity = 15, AvailableQuantity = 10 },
                new BatchEntity { MedicineId = 3, SupplierId = 1, SupplierName = "MedCore Pharmaceuticals Ltd", BatchNumber = "ATV-2026-03", ManufacturingDate = today.AddMonths(-3), ExpiryDate = today.AddMonths(11), PurchasePrice = 12.20m, SellingPrice = 18.75m, InitialQuantity = 75, AvailableQuantity = 68 },
                new BatchEntity { MedicineId = 4, SupplierId = 2, SupplierName = "GlobalHealth Distributors", BatchNumber = "MET-2026-07", ManufacturingDate = today.AddMonths(-4), ExpiryDate = today.AddDays(45), PurchasePrice = 5.80m, SellingPrice = 9.40m, InitialQuantity = 20, AvailableQuantity = 20 },
                new BatchEntity { MedicineId = 5, SupplierId = 3, SupplierName = "Apex BioSupply", BatchNumber = "AZM-2026-A", ManufacturingDate = today.AddMonths(-10), ExpiryDate = today.AddDays(5), PurchasePrice = 9.50m, SellingPrice = 15.00m, InitialQuantity = 10, AvailableQuantity = 10 },
                new BatchEntity { MedicineId = 5, SupplierId = 3, SupplierName = "Apex BioSupply", BatchNumber = "AZM-2026-B", ManufacturingDate = today.AddMonths(-3), ExpiryDate = today.AddMonths(8), PurchasePrice = 9.50m, SellingPrice = 15.00m, InitialQuantity = 40, AvailableQuantity = 40 },
                new BatchEntity { MedicineId = 6, SupplierId = 4, SupplierName = "NovaMed Logistics", BatchNumber = "OMP-2026-01", ManufacturingDate = today.AddMonths(-8), ExpiryDate = today.AddDays(21), PurchasePrice = 5.00m, SellingPrice = 8.50m, InitialQuantity = 20, AvailableQuantity = 20 },
                new BatchEntity { MedicineId = 6, SupplierId = 4, SupplierName = "NovaMed Logistics", BatchNumber = "OMP-2026-02", ManufacturingDate = today.AddMonths(-1), ExpiryDate = today.AddMonths(16), PurchasePrice = 5.10m, SellingPrice = 8.50m, InitialQuantity = 80, AvailableQuantity = 80 },
                new BatchEntity { MedicineId = 7, SupplierId = 4, SupplierName = "NovaMed Logistics", BatchNumber = "SAL-2026-01", ManufacturingDate = today.AddMonths(-6), ExpiryDate = today.AddDays(43), PurchasePrice = 14.00m, SellingPrice = 22.00m, InitialQuantity = 30, AvailableQuantity = 30 },
                new BatchEntity { MedicineId = 8, SupplierId = 2, SupplierName = "GlobalHealth Distributors", BatchNumber = "CTZ-2026-01", ManufacturingDate = today.AddMonths(-1), ExpiryDate = today.AddMonths(12), PurchasePrice = 2.10m, SellingPrice = 3.80m, InitialQuantity = 120, AvailableQuantity = 120 },
                new BatchEntity { MedicineId = 9, SupplierId = 1, SupplierName = "MedCore Pharmaceuticals Ltd", BatchNumber = "LOS-2026-01", ManufacturingDate = today.AddMonths(-2), ExpiryDate = today.AddMonths(10), PurchasePrice = 7.20m, SellingPrice = 11.20m, InitialQuantity = 18, AvailableQuantity = 18 },
                new BatchEntity { MedicineId = 10, SupplierId = 3, SupplierName = "Apex BioSupply", BatchNumber = "CIP-2026-01", ManufacturingDate = today.AddMonths(-7), ExpiryDate = today.AddDays(14), PurchasePrice = 9.40m, SellingPrice = 14.80m, InitialQuantity = 35, AvailableQuantity = 24 },
                new BatchEntity { MedicineId = 10, SupplierId = 3, SupplierName = "Apex BioSupply", BatchNumber = "CIP-2026-02", ManufacturingDate = today.AddMonths(-1), ExpiryDate = today.AddMonths(15), PurchasePrice = 9.40m, SellingPrice = 14.80m, InitialQuantity = 90, AvailableQuantity = 90 },
                new BatchEntity { MedicineId = 11, SupplierId = 2, SupplierName = "GlobalHealth Distributors", BatchNumber = "IBU-2026-01", ManufacturingDate = today.AddMonths(-5), ExpiryDate = today.AddDays(52), PurchasePrice = 3.10m, SellingPrice = 5.60m, InitialQuantity = 80, AvailableQuantity = 64 },
                new BatchEntity { MedicineId = 11, SupplierId = 2, SupplierName = "GlobalHealth Distributors", BatchNumber = "IBU-2026-02", ManufacturingDate = today.AddMonths(-1), ExpiryDate = today.AddMonths(18), PurchasePrice = 3.10m, SellingPrice = 5.60m, InitialQuantity = 180, AvailableQuantity = 180 },
                new BatchEntity { MedicineId = 12, SupplierId = 1, SupplierName = "MedCore Pharmaceuticals Ltd", BatchNumber = "AML-2026-01", ManufacturingDate = today.AddMonths(-3), ExpiryDate = today.AddMonths(11), PurchasePrice = 6.00m, SellingPrice = 9.90m, InitialQuantity = 110, AvailableQuantity = 98 },
                new BatchEntity { MedicineId = 13, SupplierId = 5, SupplierName = "Vanguard Pharma Corp", BatchNumber = "INS-2026-01", ManufacturingDate = today.AddMonths(-4), ExpiryDate = today.AddDays(26), PurchasePrice = 33.00m, SellingPrice = 48.50m, InitialQuantity = 16, AvailableQuantity = 12 },
                new BatchEntity { MedicineId = 14, SupplierId = 4, SupplierName = "NovaMed Logistics", BatchNumber = "PAN-2026-01", ManufacturingDate = today.AddMonths(-2), ExpiryDate = today.AddMonths(13), PurchasePrice = 6.20m, SellingPrice = 10.25m, InitialQuantity = 95, AvailableQuantity = 95 },
                new BatchEntity { MedicineId = 15, SupplierId = 6, SupplierName = "Zenith Clinical Supply", BatchNumber = "MNT-2025-88", ManufacturingDate = today.AddMonths(-14), ExpiryDate = today.AddDays(-9), PurchasePrice = 8.40m, SellingPrice = 13.40m, InitialQuantity = 12, AvailableQuantity = 8 },
                new BatchEntity { MedicineId = 15, SupplierId = 6, SupplierName = "Zenith Clinical Supply", BatchNumber = "MNT-2026-02", ManufacturingDate = today.AddMonths(-2), ExpiryDate = today.AddMonths(10), PurchasePrice = 8.50m, SellingPrice = 13.40m, InitialQuantity = 60, AvailableQuantity = 54 },
                new BatchEntity { MedicineId = 16, SupplierId = 5, SupplierName = "Vanguard Pharma Corp", BatchNumber = "HYD-2026-01", ManufacturingDate = today.AddMonths(-3), ExpiryDate = today.AddMonths(9), PurchasePrice = 4.60m, SellingPrice = 7.90m, InitialQuantity = 55, AvailableQuantity = 49 },
                new BatchEntity { MedicineId = 17, SupplierId = 6, SupplierName = "Zenith Clinical Supply", BatchNumber = "VTD-2026-01", ManufacturingDate = today.AddMonths(-1), ExpiryDate = today.AddMonths(20), PurchasePrice = 6.40m, SellingPrice = 11.00m, InitialQuantity = 160, AvailableQuantity = 150 },
                new BatchEntity { MedicineId = 18, SupplierId = 3, SupplierName = "Apex BioSupply", BatchNumber = "OSL-2026-01", ManufacturingDate = today.AddMonths(-5), ExpiryDate = today.AddDays(11), PurchasePrice = 23.00m, SellingPrice = 34.00m, InitialQuantity = 14, AvailableQuantity = 10 },
                new BatchEntity { MedicineId = 19, SupplierId = 5, SupplierName = "Vanguard Pharma Corp", BatchNumber = "MOX-2026-01", ManufacturingDate = today.AddMonths(-2), ExpiryDate = today.AddMonths(7), PurchasePrice = 16.00m, SellingPrice = 24.50m, InitialQuantity = 45, AvailableQuantity = 42 }
            };

            foreach (var b in batchesToSeed)
            {
                if (!await db.Batches.AnyAsync(x => x.MedicineId == b.MedicineId && x.BatchNumber == b.BatchNumber))
                {
                    db.Batches.Add(b);
                    await db.SaveChangesAsync();

                    db.StockMovements.Add(new StockMovementEntity
                    {
                        MedicineId = b.MedicineId,
                        BatchId = b.Id,
                        MovementType = StockMovementType.PurchaseReceipt,
                        QuantityDelta = b.InitialQuantity,
                        QuantityAfter = b.AvailableQuantity,
                        ReferenceNumber = b.BatchNumber,
                        Notes = $"Initial stock receipt ({b.BatchNumber})"
                    });
                    await db.SaveChangesAsync();
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "StockService database initialization skipped or failed.");
        }
    }
}
