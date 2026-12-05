using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using PharmaStock.MVC.Models.Entities;
using PharmaStock.Shared.DTOs;
using PharmaStock.Shared.Enums;
using PharmaStock.Shared.Validation;

namespace PharmaStock.MVC.Models.ViewModels;

public sealed class DashboardViewModel
{
    public DashboardSummaryDto Summary { get; set; } = new(0, 0, 0, 0, 0, 0, 0, 0m);
    public IReadOnlyList<NearExpiryReportItemDto> NearExpiryItems { get; set; } = [];
    public IReadOnlyList<ReorderSuggestionDto> ReorderSuggestions { get; set; } = [];
    public bool DatabaseConnected { get; set; } = true;
    public string? DatabaseStatusMessage { get; set; }
}

public sealed class MedicineFormViewModel
{
    public int Id { get; set; }

    [Required, StringLength(150)]
    [Display(Name = "Medicine Name")]
    public string Name { get; set; } = string.Empty;

    [Required, StringLength(150)]
    [Display(Name = "Generic Name")]
    public string GenericName { get; set; } = string.Empty;

    [Required, StringLength(40)]
    [Remote(action: "IsSkuAvailable", controller: "Medicines", AdditionalFields = nameof(Id),
        ErrorMessage = "This SKU is already assigned to another medicine.")]
    public string Sku { get; set; } = string.Empty;

    [Required]
    [Display(Name = "Category")]
    public int CategoryId { get; set; }

    [Range(0, 100000)]
    [Display(Name = "Reorder Level")]
    public int ReorderLevel { get; set; } = 20;

    [Range(1, 500000)]
    [Display(Name = "Target Stock Level")]
    public int TargetStockLevel { get; set; } = 100;

    [Range(0.01, 1000000)]
    [Display(Name = "Unit Selling Price")]
    public decimal UnitPrice { get; set; }

    [StringLength(500)]
    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;

    public IEnumerable<SelectListItem> Categories { get; set; } = [];
}

public sealed class BatchFormViewModel : IValidatableObject
{
    [Required]
    [Display(Name = "Medicine")]
    public int MedicineId { get; set; }

    [Required]
    [Display(Name = "Supplier")]
    public int SupplierId { get; set; }

    [Required, StringLength(60)]
    [Display(Name = "Batch Number")]
    [Remote(action: "IsBatchNumberAvailable", controller: "Batches", AdditionalFields = nameof(MedicineId),
        ErrorMessage = "This batch number already exists for the selected medicine.")]
    public string BatchNumber { get; set; } = string.Empty;

    [Required, DataType(DataType.Date)]
    [Display(Name = "Manufacturing Date")]
    public DateOnly ManufacturingDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(-1));

    [Required, DataType(DataType.Date)]
    [Display(Name = "Expiry Date")]
    [FutureDate(ErrorMessage = "Expiry date must be in the future.")]
    [DateAfter(nameof(ManufacturingDate), ErrorMessage = "Expiry date must be after manufacturing date.")]
    public DateOnly ExpiryDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(12));

    [Required, Range(0.01, 1000000)]
    [Display(Name = "Purchase Price")]
    public decimal PurchasePrice { get; set; }

    [Required, Range(0.01, 1000000)]
    [Display(Name = "Selling Price")]
    public decimal SellingPrice { get; set; }

    [Required, Range(1, 1000000)]
    public int Quantity { get; set; }

    public IEnumerable<SelectListItem> Medicines { get; set; } = [];
    public IEnumerable<SelectListItem> Suppliers { get; set; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (ExpiryDate <= ManufacturingDate)
        {
            yield return new ValidationResult(
                "Expiry date must be later than manufacturing date.",
                new[] { nameof(ExpiryDate) });
        }

        if (SellingPrice < PurchasePrice)
        {
            yield return new ValidationResult(
                "Selling price cannot be lower than purchase price.",
                new[] { nameof(SellingPrice) });
        }
    }
}

public sealed class SaleCreateViewModel
{
    [StringLength(120)]
    [Display(Name = "Customer / Patient Name")]
    public string? CustomerName { get; set; }

    [StringLength(80)]
    [Display(Name = "Prescription Reference")]
    public string? PrescriptionReference { get; set; }

    [Required]
    [Display(Name = "Medicine")]
    public int MedicineId { get; set; }

    [Required, Range(1, 100000)]
    public int Quantity { get; set; } = 1;

    public IEnumerable<SelectListItem> Medicines { get; set; } = [];
    public IReadOnlyList<SaleHistoryRowViewModel> RecentSales { get; set; } = [];
    public SaleResultDto? LastSaleResult { get; set; }
}

public sealed record SaleHistoryRowViewModel(
    string InvoiceNumber,
    string CustomerName,
    decimal TotalAmount,
    DateTime SaleDateUtc,
    IReadOnlyList<string> BatchLines);

public sealed record MedicineDetailsViewModel(
    MedicineDetailDto Medicine,
    IReadOnlyList<BatchDto> Batches);

public sealed record PurchaseOrderRowViewModel(
    int Id,
    string OrderNumber,
    int SupplierId,
    string SupplierName,
    PurchaseOrderStatus Status,
    decimal TotalAmount,
    string? Notes,
    DateTime CreatedAtUtc,
    IReadOnlyList<PurchaseOrderItemRowViewModel> Items);

public sealed record PurchaseOrderItemRowViewModel(
    int MedicineId,
    string MedicineName,
    int OrderedQuantity,
    int ReceivedQuantity,
    decimal UnitCost);

public sealed class AdminCreateUserViewModel
{
    [Required, StringLength(120)]
    public string FullName { get; set; } = string.Empty;

    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required, StringLength(100, MinimumLength = 8)]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Required]
    public string Role { get; set; } = "Pharmacist";

    public int? SupplierId { get; set; }
}

public sealed class PurchaseOrderCreateViewModel
{
    [Required]
    [Display(Name = "Medicine")]
    public int MedicineId { get; set; }

    [Required]
    [Display(Name = "Supplier")]
    public int SupplierId { get; set; }

    [Required, Range(1, 100000)]
    public int Quantity { get; set; } = 50;

    [StringLength(300)]
    public string? Notes { get; set; }

    public IEnumerable<SelectListItem> Medicines { get; set; } = [];
    public IEnumerable<SelectListItem> Suppliers { get; set; } = [];
}

public sealed class LoginViewModel
{
    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required, DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    public bool RememberMe { get; set; }
    public string? ReturnUrl { get; set; }
}

public sealed class RegisterViewModel
{
    [Required, StringLength(120)]
    [Display(Name = "Full Name")]
    public string FullName { get; set; } = string.Empty;

    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required, StringLength(100, MinimumLength = 8)]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Required, DataType(DataType.Password)]
    [Compare(nameof(Password), ErrorMessage = "Passwords do not match.")]
    [Display(Name = "Confirm Password")]
    public string ConfirmPassword { get; set; } = string.Empty;

    [Required]
    public string Role { get; set; } = "Pharmacist";
}

public sealed class AiAssistantViewModel
{
    public string Question { get; set; } = "Which medicines expire this month and what should we reorder?";
    public string? AnswerMarkdown { get; set; }
    public IReadOnlyList<NearExpiryReportItemDto> ExpiringThisMonth { get; set; } = [];
    public IReadOnlyList<ReorderSuggestionDto> ReorderSuggestions { get; set; } = [];
    public IReadOnlyList<string> GroundedPolicyCitations { get; set; } = [];
    public bool RequirePurchaseOrderConfirmation { get; set; }
}
