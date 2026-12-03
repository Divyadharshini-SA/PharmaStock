using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using PharmaStock.Shared.Enums;

namespace PharmaStock.MVC.Models.Entities;

public class Sale : AuditableEntity
{
    public int Id { get; set; }

    [Required, StringLength(50)]
    public string InvoiceNumber { get; set; } = string.Empty;

    [StringLength(120)]
    public string? CustomerName { get; set; }

    [StringLength(80)]
    public string? PrescriptionReference { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal TotalAmount { get; set; }

    public SaleStatus Status { get; set; } = SaleStatus.Completed;

    [StringLength(120)]
    public string SoldBy { get; set; } = string.Empty;

    public DateTime SaleDateUtc { get; set; } = DateTime.UtcNow;

    public ICollection<SaleItem> Items { get; set; } = new List<SaleItem>();
}

public class SaleItem : AuditableEntity
{
    public int Id { get; set; }

    [Required]
    public int SaleId { get; set; }
    public Sale? Sale { get; set; }

    [Required]
    public int MedicineId { get; set; }
    public Medicine? Medicine { get; set; }

    [Required]
    public int BatchId { get; set; }
    public Batch? Batch { get; set; }

    [Range(1, 100000)]
    public int Quantity { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal UnitPrice { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal LineTotal { get; set; }
}
