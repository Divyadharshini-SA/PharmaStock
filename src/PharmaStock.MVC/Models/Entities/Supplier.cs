using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace PharmaStock.MVC.Models.Entities;

public class Supplier : AuditableEntity
{
    public int Id { get; set; }

    [Required, StringLength(150)]
    public string Name { get; set; } = string.Empty;

    [Required, StringLength(100)]
    public string ContactPerson { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(150)]
    public string Email { get; set; } = string.Empty;

    [Required, Phone, StringLength(30)]
    public string Phone { get; set; } = string.Empty;

    [StringLength(300)]
    public string Address { get; set; } = string.Empty;

    [Range(1, 90)]
    public int LeadTimeDays { get; set; } = 5;

    public bool IsActive { get; set; } = true;

    public ICollection<MedicineSupplier> MedicineSuppliers { get; set; } = new List<MedicineSupplier>();
    public ICollection<Batch> Batches { get; set; } = new List<Batch>();
    public ICollection<PurchaseOrder> PurchaseOrders { get; set; } = new List<PurchaseOrder>();
}

public class MedicineSupplier : AuditableEntity
{
    public int MedicineId { get; set; }
    public Medicine? Medicine { get; set; }

    public int SupplierId { get; set; }
    public Supplier? Supplier { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    [Range(0.01, 1000000)]
    public decimal UnitSupplyPrice { get; set; }

    public bool IsPreferred { get; set; }
}
