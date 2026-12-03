using PharmaStock.MVC.Models.Entities;
using PharmaStock.MVC.Repositories;
using PharmaStock.Shared.BusinessLogic;
using PharmaStock.Shared.DTOs;
using PharmaStock.Shared.Enums;

namespace PharmaStock.MVC.Services;

public interface IReportService
{
    Task<DashboardSummaryDto> GetDashboardSummaryAsync(CancellationToken ct = default);
    Task<IReadOnlyList<NearExpiryReportItemDto>> GetExpiryReportAsync(int? withinDays = null, CancellationToken ct = default);
}

public sealed class ReportService : IReportService
{
    private readonly IMedicineRepository _medicineRepo;
    private readonly IBatchRepository _batchRepo;
    private readonly IPurchaseOrderRepository _poRepo;
    private readonly ISaleRepository _saleRepo;

    public ReportService(
        IMedicineRepository medicineRepo,
        IBatchRepository batchRepo,
        IPurchaseOrderRepository poRepo,
        ISaleRepository saleRepo)
    {
        _medicineRepo = medicineRepo;
        _batchRepo = batchRepo;
        _poRepo = poRepo;
        _saleRepo = saleRepo;
    }

    public async Task<DashboardSummaryDto> GetDashboardSummaryAsync(CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var medicines = await _medicineRepo.GetAllWithBatchesAndSuppliersAsync(ct);
        var batches = await _batchRepo.GetAllWithDetailsAsync(null, ct);
        var pos = await _poRepo.GetAllWithDetailsAsync(null, ct);
        var totalSales = await _saleRepo.GetTotalSalesAmountAsync(ct);

        int availableStock = batches
            .Where(b => b.ExpiryDate > today && b.AvailableQuantity > 0)
            .Sum(b => b.AvailableQuantity);

        int lowStockCount = medicines.Count(m =>
            m.IsActive &&
            m.Batches.Where(b => b.ExpiryDate > today && b.AvailableQuantity > 0).Sum(b => b.AvailableQuantity) <= m.ReorderLevel);

        int nearExpiryCount = batches.Count(b =>
            b.AvailableQuantity > 0 && b.ExpiryDate > today && b.ExpiryDate <= today.AddDays(30));

        int expiredCount = batches.Count(b =>
            b.AvailableQuantity > 0 && b.ExpiryDate <= today);

        int pendingPos = pos.Count(p =>
            p.Status is PurchaseOrderStatus.PendingApproval or PurchaseOrderStatus.Approved or PurchaseOrderStatus.Ordered);

        return new DashboardSummaryDto(
            medicines.Count,
            batches.Count,
            availableStock,
            lowStockCount,
            nearExpiryCount,
            expiredCount,
            pendingPos,
            totalSales);
    }

    public async Task<IReadOnlyList<NearExpiryReportItemDto>> GetExpiryReportAsync(int? withinDays = null, CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var maxDate = withinDays.HasValue ? today.AddDays(withinDays.Value) : today.AddDays(60);
        var batches = await _batchRepo.GetBatchesExpiringUpToAsync(maxDate, ct);

        return batches.Select(b =>
        {
            int daysRemaining = b.ExpiryDate.DayNumber - today.DayNumber;
            var bucket = ReorderCalculator.ClassifyExpiry(b.ExpiryDate, today);

            return new NearExpiryReportItemDto(
                b.Id,
                b.MedicineId,
                b.Medicine?.Name ?? $"Medicine #{b.MedicineId}",
                b.BatchNumber,
                b.ExpiryDate,
                b.AvailableQuantity,
                b.Supplier?.Name ?? $"Supplier #{b.SupplierId}",
                daysRemaining,
                bucket);
        }).ToList();
    }
}
