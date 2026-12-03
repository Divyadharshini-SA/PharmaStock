using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;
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
