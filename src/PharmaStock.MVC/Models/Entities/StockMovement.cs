using System.ComponentModel.DataAnnotations;
using PharmaStock.Shared.Enums;

namespace PharmaStock.MVC.Models.Entities;

public class StockMovement : AuditableEntity
{
    public int Id { get; set; }

    [Required]
    public int MedicineId { get; set; }
    public Medicine? Medicine { get; set; }

    public int? BatchId { get; set; }
    public Batch? Batch { get; set; }

    [Required]
    public StockMovementType MovementType { get; set; }

    public int QuantityDelta { get; set; }

    public int QuantityAfter { get; set; }

    [StringLength(80)]
    public string? ReferenceNumber { get; set; }

    [StringLength(300)]
    public string? Notes { get; set; }

    [StringLength(120)]
    public string PerformedBy { get; set; } = "System";
}
