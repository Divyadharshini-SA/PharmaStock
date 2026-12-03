using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using PharmaStock.Shared.Enums;

namespace PharmaStock.MVC.Models.Entities;

public class PurchaseOrder : AuditableEntity
{
    public int Id { get; set; }

    [Required, StringLength(50)]
    public string OrderNumber { get; set; } = string.Empty;

    [Required]
    public int SupplierId { get; set; }
    public Supplier? Supplier { get; set; }

    public PurchaseOrderStatus Status { get; set; } = PurchaseOrderStatus.PendingApproval;

    [Column(TypeName = "decimal(18,2)")]
    public decimal TotalAmount { get; set; }

    [StringLength(300)]
    public string? Notes { get; set; }

    public DateOnly? ExpectedDeliveryDate { get; set; }

    [StringLength(120)]
    public string CreatedBy { get; set; } = "System";

    [StringLength(120)]
    public string? ApprovedBy { get; set; }

    public ICollection<PurchaseOrderItem> Items { get; set; } = new List<PurchaseOrderItem>();
}

public class PurchaseOrderItem : AuditableEntity
{
    public int Id { get; set; }

    [Required]
    public int PurchaseOrderId { get; set; }
    public PurchaseOrder? PurchaseOrder { get; set; }

    [Required]
    public int MedicineId { get; set; }
    public Medicine? Medicine { get; set; }

    [Range(1, 100000)]
    public int OrderedQuantity { get; set; }

    [Range(0, 100000)]
    public int ReceivedQuantity { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal UnitCost { get; set; }
}

public class AuditLog
{
    public long Id { get; set; }

    [StringLength(120)]
    public string UserName { get; set; } = "Anonymous";

    [Required, StringLength(100)]
    public string Action { get; set; } = string.Empty;

    [StringLength(100)]
    public string? EntityName { get; set; }

    [StringLength(60)]
    public string? EntityId { get; set; }

    [StringLength(1000)]
    public string? Details { get; set; }

    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
}
