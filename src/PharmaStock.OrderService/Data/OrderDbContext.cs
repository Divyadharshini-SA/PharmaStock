using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;
using MySql.Data.MySqlClient;
using PharmaStock.Shared.Enums;

namespace PharmaStock.OrderService.Data;

public class SaleEntity
{
    public int Id { get; set; }
    [Required, StringLength(50)]
    public string InvoiceNumber { get; set; } = string.Empty;
    [StringLength(120)]
    public string? CustomerName { get; set; }
    [Column(TypeName = "decimal(18,2)")]
    public decimal TotalAmount { get; set; }
    public SaleStatus Status { get; set; } = SaleStatus.Completed;
    public DateTime SaleDateUtc { get; set; } = DateTime.UtcNow;
    public ICollection<SaleItemEntity> Items { get; set; } = new List<SaleItemEntity>();
}

public class SaleItemEntity
{
    public int Id { get; set; }
    public int SaleId { get; set; }
    public SaleEntity? Sale { get; set; }
    public int MedicineId { get; set; }
    public int BatchId { get; set; }
    public int Quantity { get; set; }
    [Column(TypeName = "decimal(18,2)")]
    public decimal UnitPrice { get; set; }
    [Column(TypeName = "decimal(18,2)")]
    public decimal LineTotal { get; set; }
}

public class PurchaseOrderEntity
{
    public int Id { get; set; }
    [Required, StringLength(50)]
    public string OrderNumber { get; set; } = string.Empty;
    public int SupplierId { get; set; }
    public PurchaseOrderStatus Status { get; set; } = PurchaseOrderStatus.PendingApproval;
    [Column(TypeName = "decimal(18,2)")]
    public decimal TotalAmount { get; set; }
    [StringLength(300)]
    public string? Notes { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public ICollection<PurchaseOrderItemEntity> Items { get; set; } = new List<PurchaseOrderItemEntity>();
}

public class PurchaseOrderItemEntity
{
    public int Id { get; set; }
    public int PurchaseOrderId { get; set; }
    public PurchaseOrderEntity? PurchaseOrder { get; set; }
    public int MedicineId { get; set; }
    public int OrderedQuantity { get; set; }
    public int ReceivedQuantity { get; set; }
    [Column(TypeName = "decimal(18,2)")]
    public decimal UnitCost { get; set; }
}

public class OrderDbContext : DbContext
{
    public OrderDbContext(DbContextOptions<OrderDbContext> options) : base(options) { }

    public DbSet<SaleEntity> Sales => Set<SaleEntity>();
    public DbSet<SaleItemEntity> SaleItems => Set<SaleItemEntity>();
    public DbSet<PurchaseOrderEntity> PurchaseOrders => Set<PurchaseOrderEntity>();
    public DbSet<PurchaseOrderItemEntity> PurchaseOrderItems => Set<PurchaseOrderItemEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<SaleEntity>(e =>
        {
            e.HasIndex(s => s.InvoiceNumber).IsUnique();
            e.Property(s => s.TotalAmount).HasPrecision(18, 2);
        });
        modelBuilder.Entity<SaleItemEntity>(e =>
        {
            e.Property(si => si.UnitPrice).HasPrecision(18, 2);
            e.Property(si => si.LineTotal).HasPrecision(18, 2);
        });
        modelBuilder.Entity<PurchaseOrderEntity>(e =>
        {
            e.HasIndex(po => po.OrderNumber).IsUnique();
            e.Property(po => po.TotalAmount).HasPrecision(18, 2);
        });
        modelBuilder.Entity<PurchaseOrderItemEntity>(e =>
        {
            e.Property(poi => poi.UnitCost).HasPrecision(18, 2);
        });
    }
}

public static class OrderDbInitializer
{
    public static async Task EnsureCreatedAsync(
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
            var db = scope.ServiceProvider.GetRequiredService<OrderDbContext>();
            await db.Database.EnsureCreatedAsync();

            var salesToSeed = new[]
            {
                new SaleEntity
                {
                    InvoiceNumber = "INV-20261128-096",
                    CustomerName = "Michael Patel",
                    TotalAmount = 113.20m,
                    Status = SaleStatus.Completed,
                    SaleDateUtc = DateTime.UtcNow.AddDays(-5),
                    Items =
                    {
                        new SaleItemEntity { MedicineId = 10, BatchId = 14, Quantity = 5, UnitPrice = 14.80m, LineTotal = 74.00m },
                        new SaleItemEntity { MedicineId = 11, BatchId = 16, Quantity = 7, UnitPrice = 5.60m, LineTotal = 39.20m }
                    }
                },
                new SaleEntity
                {
                    InvoiceNumber = "INV-20261129-097",
                    CustomerName = "Claire Dubois",
                    TotalAmount = 97.00m,
                    Status = SaleStatus.Completed,
                    SaleDateUtc = DateTime.UtcNow.AddDays(-4),
                    Items =
                    {
                        new SaleItemEntity { MedicineId = 13, BatchId = 19, Quantity = 2, UnitPrice = 48.50m, LineTotal = 97.00m }
                    }
                },
                new SaleEntity
                {
                    InvoiceNumber = "INV-20261130-098",
                    CustomerName = "Robert Alvarez",
                    TotalAmount = 131.25m,
                    Status = SaleStatus.Completed,
                    SaleDateUtc = DateTime.UtcNow.AddDays(-3),
                    Items =
                    {
                        new SaleItemEntity { MedicineId = 3, BatchId = 5, Quantity = 7, UnitPrice = 18.75m, LineTotal = 131.25m }
                    }
                },
                new SaleEntity
                {
                    InvoiceNumber = "INV-20261201-101",
                    CustomerName = "Sarah Jenkins",
                    TotalAmount = 150.00m,
                    Status = SaleStatus.Completed,
                    SaleDateUtc = DateTime.UtcNow.AddDays(-2),
                    Items =
                    {
                        new SaleItemEntity { MedicineId = 1, BatchId = 1, Quantity = 12, UnitPrice = 12.50m, LineTotal = 150.00m }
                    }
                },
                new SaleEntity
                {
                    InvoiceNumber = "INV-20261202-102",
                    CustomerName = "David Kim",
                    TotalAmount = 63.00m,
                    Status = SaleStatus.Completed,
                    SaleDateUtc = DateTime.UtcNow.AddDays(-1),
                    Items =
                    {
                        new SaleItemEntity { MedicineId = 2, BatchId = 3, Quantity = 15, UnitPrice = 4.20m, LineTotal = 63.00m }
                    }
                },
                new SaleEntity
                {
                    InvoiceNumber = "INV-20261202-103",
                    CustomerName = "Amina Hassan",
                    TotalAmount = 145.20m,
                    Status = SaleStatus.Completed,
                    SaleDateUtc = DateTime.UtcNow.AddDays(-1),
                    Items =
                    {
                        new SaleItemEntity { MedicineId = 12, BatchId = 18, Quantity = 8, UnitPrice = 9.90m, LineTotal = 79.20m },
                        new SaleItemEntity { MedicineId = 17, BatchId = 24, Quantity = 6, UnitPrice = 11.00m, LineTotal = 66.00m }
                    }
                },
                new SaleEntity
                {
                    InvoiceNumber = "INV-20261203-104",
                    CustomerName = "Grace Lin",
                    TotalAmount = 104.90m,
                    Status = SaleStatus.Completed,
                    SaleDateUtc = DateTime.UtcNow.AddHours(-4),
                    Items =
                    {
                        new SaleItemEntity { MedicineId = 15, BatchId = 22, Quantity = 6, UnitPrice = 13.40m, LineTotal = 80.40m },
                        new SaleItemEntity { MedicineId = 19, BatchId = 26, Quantity = 1, UnitPrice = 24.50m, LineTotal = 24.50m }
                    }
                }
            };

            foreach (var sale in salesToSeed)
            {
                if (!await db.Sales.AnyAsync(s => s.InvoiceNumber == sale.InvoiceNumber))
                {
                    db.Sales.Add(sale);
                }
            }
            await db.SaveChangesAsync();

            var purchaseOrdersToSeed = new[]
            {
                new PurchaseOrderEntity
                {
                    OrderNumber = "PO-20261128-0998",
                    SupplierId = 1,
                    Status = PurchaseOrderStatus.Received,
                    TotalAmount = 915.00m,
                    Notes = "Atorvastatin 20mg quarterly replenishment (received)",
                    CreatedAtUtc = DateTime.UtcNow.AddDays(-5),
                    Items =
                    {
                        new PurchaseOrderItemEntity { MedicineId = 3, OrderedQuantity = 75, ReceivedQuantity = 75, UnitCost = 12.20m }
                    }
                },
                new PurchaseOrderEntity
                {
                    OrderNumber = "PO-20261130-0999",
                    SupplierId = 3,
                    Status = PurchaseOrderStatus.Ordered,
                    TotalAmount = 1140.00m,
                    Notes = "Azithromycin 250mg restock dispatched by supplier",
                    CreatedAtUtc = DateTime.UtcNow.AddDays(-3),
                    Items =
                    {
                        new PurchaseOrderItemEntity { MedicineId = 5, OrderedQuantity = 120, ReceivedQuantity = 0, UnitCost = 9.50m }
                    }
                },
                new PurchaseOrderEntity
                {
                    OrderNumber = "PO-20261202-1001",
                    SupplierId = 2,
                    Status = PurchaseOrderStatus.PendingApproval,
                    TotalAmount = 540.00m,
                    Notes = "Restock Paracetamol 500mg Tablets (below reorder level)",
                    CreatedAtUtc = DateTime.UtcNow.AddDays(-2),
                    Items =
                    {
                        new PurchaseOrderItemEntity { MedicineId = 2, OrderedQuantity = 225, ReceivedQuantity = 0, UnitCost = 2.40m }
                    }
                },
                new PurchaseOrderEntity
                {
                    OrderNumber = "PO-20261203-1002",
                    SupplierId = 4,
                    Status = PurchaseOrderStatus.Approved,
                    TotalAmount = 650.00m,
                    Notes = "Restock Omeprazole 20mg Capsules",
                    CreatedAtUtc = DateTime.UtcNow.AddDays(-1),
                    Items =
                    {
                        new PurchaseOrderItemEntity { MedicineId = 6, OrderedQuantity = 130, ReceivedQuantity = 0, UnitCost = 5.00m }
                    }
                },
                new PurchaseOrderEntity
                {
                    OrderNumber = "PO-20261203-1003",
                    SupplierId = 5,
                    Status = PurchaseOrderStatus.PendingApproval,
                    TotalAmount = 1980.00m,
                    Notes = "Cold-chain replenishment for Insulin Glargine 100U/mL Pen (below reorder level)",
                    CreatedAtUtc = DateTime.UtcNow.AddHours(-6),
                    Items =
                    {
                        new PurchaseOrderItemEntity { MedicineId = 13, OrderedQuantity = 60, ReceivedQuantity = 0, UnitCost = 33.00m }
                    }
                },
                new PurchaseOrderEntity
                {
                    OrderNumber = "PO-20261203-1004",
                    SupplierId = 6,
                    Status = PurchaseOrderStatus.Approved,
                    TotalAmount = 958.00m,
                    Notes = "Montelukast and Vitamin D3 scheduled restock",
                    CreatedAtUtc = DateTime.UtcNow.AddHours(-3),
                    Items =
                    {
                        new PurchaseOrderItemEntity { MedicineId = 15, OrderedQuantity = 60, ReceivedQuantity = 0, UnitCost = 8.50m },
                        new PurchaseOrderItemEntity { MedicineId = 17, OrderedQuantity = 70, ReceivedQuantity = 0, UnitCost = 6.40m }
                    }
                },
                new PurchaseOrderEntity
                {
                    OrderNumber = "PO-20261203-1005",
                    SupplierId = 3,
                    Status = PurchaseOrderStatus.PendingApproval,
                    TotalAmount = 1610.00m,
                    Notes = "Urgent Oseltamivir 75mg seasonal antiviral restock",
                    CreatedAtUtc = DateTime.UtcNow.AddHours(-1),
                    Items =
                    {
                        new PurchaseOrderItemEntity { MedicineId = 18, OrderedQuantity = 70, ReceivedQuantity = 0, UnitCost = 23.00m }
                    }
                }
            };

            foreach (var po in purchaseOrdersToSeed)
            {
                if (!await db.PurchaseOrders.AnyAsync(existing => existing.OrderNumber == po.OrderNumber))
                {
                    db.PurchaseOrders.Add(po);
                }
            }
            await db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "OrderService database initialization skipped or failed.");
        }
    }
}
