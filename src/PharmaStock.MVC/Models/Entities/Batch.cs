using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using PharmaStock.Shared.Validation;

namespace PharmaStock.MVC.Models.Entities;

public class Batch : AuditableEntity, IValidatableObject
{
    public int Id { get; set; }

    [Required]
    public int MedicineId { get; set; }
    public Medicine? Medicine { get; set; }

    [Required]
    public int SupplierId { get; set; }
    public Supplier? Supplier { get; set; }

    [Required, StringLength(60)]
    public string BatchNumber { get; set; } = string.Empty;

    [Required]
    public DateOnly ManufacturingDate { get; set; }

    [Required]
    [FutureDate(ErrorMessage = "Expiry date must be in the future.")]
    [DateAfter(nameof(ManufacturingDate), ErrorMessage = "Expiry date must be after manufacturing date.")]
    public DateOnly ExpiryDate { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    [Range(0.01, 1000000)]
    public decimal PurchasePrice { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    [Range(0.01, 1000000)]
    public decimal SellingPrice { get; set; }

    [Range(1, 1000000)]
    public int InitialQuantity { get; set; }

    [Range(0, 1000000)]
    public int AvailableQuantity { get; set; }

    public ICollection<StockMovement> StockMovements { get; set; } = new List<StockMovement>();
    public ICollection<SaleItem> SaleItems { get; set; } = new List<SaleItem>();

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (ExpiryDate <= ManufacturingDate)
        {
            yield return new ValidationResult(
                "Expiry date must be later than manufacturing date.",
                new[] { nameof(ExpiryDate), nameof(ManufacturingDate) });
        }

        if (SellingPrice < PurchasePrice)
        {
            yield return new ValidationResult(
                "Selling price cannot be lower than purchase price.",
                new[] { nameof(SellingPrice), nameof(PurchasePrice) });
        }

        if (AvailableQuantity > InitialQuantity)
        {
            yield return new ValidationResult(
                "Available quantity cannot exceed initial batch quantity.",
                new[] { nameof(AvailableQuantity), nameof(InitialQuantity) });
        }
    }
}
