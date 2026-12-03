using PharmaStock.Shared.Enums;

namespace PharmaStock.Shared.DTOs;

public sealed record MedicineDto(
    int Id,
    string Name,
    string GenericName,
    string Sku,
    int CategoryId,
    string CategoryName,
    int ReorderLevel,
    int TargetStockLevel,
    decimal UnitPrice,
    int TotalAvailableStock,
    bool IsActive,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);

public sealed record CreateMedicineRequest(
    string Name,
    string GenericName,
    string Sku,
    int CategoryId,
    int ReorderLevel,
    int TargetStockLevel,
    decimal UnitPrice,
    string? Description);

public sealed record BatchDto(
    int Id,
    int MedicineId,
    string MedicineName,
    int SupplierId,
    string SupplierName,
    string BatchNumber,
    DateOnly ManufacturingDate,
    DateOnly ExpiryDate,
    decimal PurchasePrice,
    decimal SellingPrice,
    int InitialQuantity,
    int AvailableQuantity);

public sealed record CreateBatchRequest(
    int MedicineId,
    int SupplierId,
    string BatchNumber,
    DateOnly ManufacturingDate,
    DateOnly ExpiryDate,
    decimal PurchasePrice,
    decimal SellingPrice,
    int Quantity);

public sealed record SupplierDto(
    int Id,
    string Name,
    string ContactPerson,
    string Email,
    string Phone,
    string Address,
    int LeadTimeDays,
    bool IsActive);

public sealed record SaleLineRequest(int MedicineId, int Quantity);

public sealed record CreateSaleRequest(
    string? CustomerName,
    string? PrescriptionReference,
    IReadOnlyList<SaleLineRequest> Items);

public sealed record FefoDeductionDetail(
    int BatchId,
    string BatchNumber,
    DateOnly ExpiryDate,
    int DeductedQuantity,
    decimal UnitPrice);

public sealed record SaleResultDto(
    int SaleId,
    string InvoiceNumber,
    decimal TotalAmount,
    DateTime SaleDateUtc,
    IReadOnlyList<FefoDeductionDetail> Deductions);

public sealed record NearExpiryReportItemDto(
    int BatchId,
    int MedicineId,
    string MedicineName,
    string BatchNumber,
    DateOnly ExpiryDate,
    int AvailableQuantity,
    string SupplierName,
    int DaysUntilExpiry,
    ExpiryBucket Bucket);

public sealed record ReorderSuggestionDto(
    int MedicineId,
    string MedicineName,
    string Sku,
    int AvailableStock,
    int ReorderLevel,
    int TargetStockLevel,
    int SuggestedQuantity,
    int? PreferredSupplierId,
    string? PreferredSupplierName,
    bool HasActivePurchaseOrder);

public sealed record DashboardSummaryDto(
    int TotalMedicines,
    int TotalBatches,
    int AvailableStock,
    int LowStockMedicines,
    int NearExpiryMedicines,
    int ExpiredMedicines,
    int PendingPurchaseOrders,
    decimal TotalSalesAmount);
