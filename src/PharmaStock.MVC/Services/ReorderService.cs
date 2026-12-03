using PharmaStock.MVC.Models.Entities;
using PharmaStock.MVC.Repositories;
using PharmaStock.Shared.BusinessLogic;
using PharmaStock.Shared.DTOs;
using PharmaStock.Shared.Enums;
using PharmaStock.Shared.Exceptions;

namespace PharmaStock.MVC.Services;

public interface IReorderService
{
    Task<IReadOnlyList<ReorderSuggestionDto>> GetReorderSuggestionsAsync(CancellationToken ct = default);
    Task<PurchaseOrder> GeneratePurchaseOrderAsync(int medicineId, int supplierId, int quantity, string createdBy, string? notes = null, CancellationToken ct = default);
    Task<PurchaseOrder?> TryAutoGeneratePurchaseOrderAsync(int medicineId, string triggeredBy, CancellationToken ct = default);
    Task ReceivePurchaseOrderAsync(int purchaseOrderId, string receivedBy, CancellationToken ct = default);
}

public sealed class ReorderService : IReorderService
{
    private readonly IMedicineRepository _medicineRepo;
    private readonly IPurchaseOrderRepository _poRepo;
    private readonly IRepository<Supplier> _supplierRepo;
    private readonly IBatchRepository _batchRepo;
    private readonly IRepository<StockMovement> _movementRepo;
    private readonly IUnitOfWork _unitOfWork;

    public ReorderService(
        IMedicineRepository medicineRepo,
        IPurchaseOrderRepository poRepo,
        IRepository<Supplier> supplierRepo,
        IBatchRepository batchRepo,
        IRepository<StockMovement> movementRepo,
        IUnitOfWork unitOfWork)
    {
        _medicineRepo = medicineRepo;
        _poRepo = poRepo;
        _supplierRepo = supplierRepo;
        _batchRepo = batchRepo;
        _movementRepo = movementRepo;
        _unitOfWork = unitOfWork;
    }

    public async Task<IReadOnlyList<ReorderSuggestionDto>> GetReorderSuggestionsAsync(CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var medicines = await _medicineRepo.GetAllWithBatchesAndSuppliersAsync(ct);
        var suggestions = new List<ReorderSuggestionDto>();

        foreach (var m in medicines.Where(x => x.IsActive))
        {
            int available = m.Batches
                .Where(b => b.ExpiryDate > today && b.AvailableQuantity > 0)
                .Sum(b => b.AvailableQuantity);

            if (available > m.ReorderLevel)
            {
                continue;
            }

            int suggestedQty = ReorderCalculator.CalculateSuggestedQuantity(available, m.ReorderLevel, m.TargetStockLevel);
            var preferred = m.MedicineSuppliers.FirstOrDefault(ms => ms.IsPreferred)
                            ?? m.MedicineSuppliers.FirstOrDefault();
            bool hasActivePo = await _poRepo.HasActivePurchaseOrderForMedicineAsync(m.Id, ct);

            suggestions.Add(new ReorderSuggestionDto(
                m.Id,
                m.Name,
                m.Sku,
                available,
                m.ReorderLevel,
                m.TargetStockLevel,
                suggestedQty,
                preferred?.SupplierId,
                preferred?.Supplier?.Name,
                hasActivePo));
        }

        return suggestions;
    }

    public async Task<PurchaseOrder> GeneratePurchaseOrderAsync(
        int medicineId, int supplierId, int quantity, string createdBy, string? notes = null, CancellationToken ct = default)
    {
        if (quantity <= 0)
        {
            throw new PharmaStockException("Reorder quantity must be greater than zero.", "INVALID_QUANTITY");
        }

        if (await _poRepo.HasActivePurchaseOrderForMedicineAsync(medicineId, ct))
        {
            throw new DuplicateActivePurchaseOrderException(medicineId);
        }

        var medicine = await _medicineRepo.GetByIdWithDetailsAsync(medicineId, ct)
            ?? throw new PharmaStockException($"Medicine #{medicineId} not found.", "NOT_FOUND");
        var supplier = await _supplierRepo.GetByIdAsync(supplierId, ct)
            ?? throw new PharmaStockException($"Supplier #{supplierId} not found.", "NOT_FOUND");

        decimal unitCost = medicine.MedicineSuppliers
            .FirstOrDefault(ms => ms.SupplierId == supplierId)?.UnitSupplyPrice
            ?? Math.Round(medicine.UnitPrice * 0.70m, 2);

        var po = new PurchaseOrder
        {
            OrderNumber = $"PO-{DateTime.UtcNow:yyyyMMdd}-{Random.Shared.Next(1000, 9999)}",
            SupplierId = supplier.Id,
            Status = PurchaseOrderStatus.PendingApproval,
            TotalAmount = unitCost * quantity,
            ExpectedDeliveryDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(supplier.LeadTimeDays)),
            CreatedBy = createdBy,
            Notes = notes ?? $"Reorder for {medicine.Name} (SKU: {medicine.Sku})",
            Items =
            {
                new PurchaseOrderItem
                {
                    MedicineId = medicine.Id,
                    OrderedQuantity = quantity,
                    ReceivedQuantity = 0,
                    UnitCost = unitCost
                }
            }
        };

        await _poRepo.AddAsync(po, ct);
        await _poRepo.SaveChangesAsync(ct);
        return po;
    }

    public async Task<PurchaseOrder?> TryAutoGeneratePurchaseOrderAsync(
        int medicineId, string triggeredBy, CancellationToken ct = default)
    {
        if (await _poRepo.HasActivePurchaseOrderForMedicineAsync(medicineId, ct))
        {
            return null;
        }

        var medicine = await _medicineRepo.GetByIdWithDetailsAsync(medicineId, ct);
        if (medicine is null)
        {
            return null;
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        int available = medicine.Batches
            .Where(b => b.ExpiryDate > today && b.AvailableQuantity > 0)
            .Sum(b => b.AvailableQuantity);

        if (available > medicine.ReorderLevel)
        {
            return null;
        }

        var supplierLink = medicine.MedicineSuppliers.FirstOrDefault(ms => ms.IsPreferred)
                           ?? medicine.MedicineSuppliers.FirstOrDefault();

        int supplierId;
        if (supplierLink is not null)
        {
            supplierId = supplierLink.SupplierId;
        }
        else
        {
            var suppliers = await _supplierRepo.GetAllAsync(ct);
            var fallback = suppliers.FirstOrDefault(s => s.IsActive);
            if (fallback is null)
            {
                return null;
            }
            supplierId = fallback.Id;
        }

        int qty = ReorderCalculator.CalculateSuggestedQuantity(available, medicine.ReorderLevel, medicine.TargetStockLevel);
        if (qty <= 0)
        {
            return null;
        }

        return await GeneratePurchaseOrderAsync(
            medicineId,
            supplierId,
            qty,
            triggeredBy,
            $"Auto-generated reorder when stock dropped to {available} (reorder level: {medicine.ReorderLevel}).",
            ct);
    }

    public async Task ReceivePurchaseOrderAsync(int purchaseOrderId, string receivedBy, CancellationToken ct = default)
    {
        var po = await _poRepo.GetByIdWithItemsAsync(purchaseOrderId, ct)
            ?? throw new PharmaStockException($"Purchase Order #{purchaseOrderId} not found.", "NOT_FOUND");

        if (po.Status is PurchaseOrderStatus.Received or PurchaseOrderStatus.Cancelled)
        {
            throw new PharmaStockException($"Purchase Order {po.OrderNumber} is already {po.Status}.", "INVALID_PO_STATE");
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        await _unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            foreach (var item in po.Items)
            {
                int remaining = item.OrderedQuantity - item.ReceivedQuantity;
                if (remaining <= 0)
                {
                    continue;
                }

                var med = await _medicineRepo.GetByIdAsync(item.MedicineId, token);
                string batchNo = $"RCV-{po.Id}-{item.MedicineId}-{DateTime.UtcNow:HHmmss}";

                var batch = new Batch
                {
                    MedicineId = item.MedicineId,
                    SupplierId = po.SupplierId,
                    BatchNumber = batchNo,
                    ManufacturingDate = today.AddDays(-7),
                    ExpiryDate = today.AddMonths(18),
                    PurchasePrice = item.UnitCost,
                    SellingPrice = med?.UnitPrice ?? Math.Round(item.UnitCost * 1.3m, 2),
                    InitialQuantity = remaining,
                    AvailableQuantity = remaining
                };

                await _batchRepo.AddAsync(batch, token);
                await _unitOfWork.SaveChangesAsync(token);

                await _movementRepo.AddAsync(new StockMovement
                {
                    MedicineId = item.MedicineId,
                    BatchId = batch.Id,
                    MovementType = StockMovementType.PurchaseReceipt,
                    QuantityDelta = remaining,
                    QuantityAfter = remaining,
                    ReferenceNumber = po.OrderNumber,
                    Notes = $"Received from {po.OrderNumber}",
                    PerformedBy = receivedBy
                }, token);

                item.ReceivedQuantity = item.OrderedQuantity;
            }

            po.Status = PurchaseOrderStatus.Received;
            _poRepo.Update(po);
            await _unitOfWork.SaveChangesAsync(token);
        }, ct);
    }
}
