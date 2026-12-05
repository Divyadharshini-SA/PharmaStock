using System.ComponentModel.DataAnnotations;
using PharmaStock.Shared.BusinessLogic;
using PharmaStock.Shared.Enums;

namespace PharmaStock.Shared.DTOs;

public sealed record TokenLoginRequest(
    [Required, EmailAddress] string Email,
    [Required] string Password);

public sealed record TokenLoginResponse(
    string AccessToken,
    DateTime ExpiresUtc,
    IReadOnlyList<string> Roles,
    int? SupplierId);

public sealed record CategoryDto(int Id, string Name, string? Description);

public sealed record CreateCategoryRequest(
    [Required, StringLength(100)] string Name,
    [StringLength(300)] string? Description);

public sealed record CreateSupplierRequest(
    [Required, StringLength(150)] string Name,
    [Required, StringLength(100)] string ContactPerson,
    [Required, EmailAddress, StringLength(150)] string Email,
    [Required, StringLength(30)] string Phone,
    [StringLength(300)] string Address,
    [Range(1, 90)] int LeadTimeDays);

public sealed record UpdateMedicineRequest(
    [Required, StringLength(150)] string Name,
    [Required, StringLength(150)] string GenericName,
    [Required, StringLength(40)] string Sku,
    [Range(1, int.MaxValue)] int CategoryId,
    [Range(0, 100000)] int ReorderLevel,
    [Range(1, 500000)] int TargetStockLevel,
    [Range(0.01, 1000000)] decimal UnitPrice,
    [StringLength(500)] string? Description,
    bool IsActive);

public sealed record MedicineDetailDto(
    int Id,
    string Name,
    string GenericName,
    string Sku,
    int CategoryId,
    string CategoryName,
    int ReorderLevel,
    int TargetStockLevel,
    decimal UnitPrice,
    string? Description,
    bool IsActive,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);

public sealed record CatalogSyncRequest(
    int Id,
    string Name,
    string Sku,
    int ReorderLevel,
    int TargetStockLevel,
    int? PreferredSupplierId,
    string? PreferredSupplierName);

public sealed record FefoDeductApiRequest(
    [Range(1, int.MaxValue)] int MedicineId,
    [Range(1, 100000)] int Quantity,
    [Required, StringLength(60)] string ReferenceNumber);

public sealed record FefoDeductApiResponse(
    IReadOnlyList<FefoAllocationItem> Deductions,
    int RemainingStock,
    bool TriggeredLowStockAlert);

public sealed record StockMovementDto(
    int Id,
    int MedicineId,
    string MedicineName,
    int? BatchId,
    string? BatchNumber,
    StockMovementType MovementType,
    int QuantityDelta,
    int QuantityAfter,
    string? ReferenceNumber,
    string? Notes,
    DateTime CreatedAtUtc);

public sealed record StockSummaryDto(
    int TotalBatches,
    int AvailableStock,
    int NearExpiry30Count,
    int ExpiredCount);

public sealed record RecordSaleApiRequest(
    string InvoiceNumber,
    string? CustomerName,
    IReadOnlyList<RecordSaleLineDto> Items);

public sealed record RecordSaleLineDto(
    int MedicineId,
    int BatchId,
    int Quantity,
    decimal UnitPrice,
    decimal LineTotal);

public sealed record SaleRecordDto(
    int Id,
    string InvoiceNumber,
    string? CustomerName,
    decimal TotalAmount,
    SaleStatus Status,
    DateTime SaleDateUtc,
    IReadOnlyList<SaleItemRecordDto> Items);

public sealed record SaleItemRecordDto(
    int Id,
    int MedicineId,
    int BatchId,
    int Quantity,
    decimal UnitPrice,
    decimal LineTotal);

public sealed record CreatePurchaseOrderApiRequest(
    [Range(1, int.MaxValue)] int MedicineId,
    [Range(1, int.MaxValue)] int SupplierId,
    [Range(1, 100000)] int Quantity,
    [Range(0.01, 1000000)] decimal UnitCost,
    [StringLength(300)] string? Notes);

public sealed record PurchaseOrderRecordDto(
    int Id,
    string OrderNumber,
    int SupplierId,
    PurchaseOrderStatus Status,
    decimal TotalAmount,
    string? Notes,
    DateTime CreatedAtUtc,
    IReadOnlyList<PurchaseOrderItemRecordDto> Items);

public sealed record PurchaseOrderItemRecordDto(
    int Id,
    int MedicineId,
    int OrderedQuantity,
    int ReceivedQuantity,
    decimal UnitCost);

public sealed record OrderSummaryDto(
    int PendingPurchaseOrders,
    decimal TotalSalesAmount);
