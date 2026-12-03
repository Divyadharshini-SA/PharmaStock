using PharmaStock.MVC.Models.Entities;
using PharmaStock.MVC.Repositories;
using PharmaStock.Shared.BusinessLogic;
using PharmaStock.Shared.DTOs;
using PharmaStock.Shared.Enums;
using PharmaStock.Shared.Events;
using PharmaStock.Shared.Exceptions;

namespace PharmaStock.MVC.Services;

public interface ISaleService
{
    Task<SaleResultDto> ProcessFefoSaleAsync(CreateSaleRequest request, string soldBy, CancellationToken ct = default);
    Task<IReadOnlyList<Sale>> GetRecentSalesAsync(int count = 50, CancellationToken ct = default);
}

public sealed class SaleService : ISaleService
{
    private readonly IMedicineRepository _medicineRepo;
    private readonly IBatchRepository _batchRepo;
    private readonly ISaleRepository _saleRepo;
    private readonly IRepository<StockMovement> _movementRepo;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IStockAlertPublisher _alertPublisher;

    public SaleService(
        IMedicineRepository medicineRepo,
        IBatchRepository batchRepo,
        ISaleRepository saleRepo,
        IRepository<StockMovement> movementRepo,
        IUnitOfWork unitOfWork,
        IStockAlertPublisher alertPublisher)
    {
        _medicineRepo = medicineRepo;
        _batchRepo = batchRepo;
        _saleRepo = saleRepo;
        _movementRepo = movementRepo;
        _unitOfWork = unitOfWork;
        _alertPublisher = alertPublisher;
    }

    public async Task<SaleResultDto> ProcessFefoSaleAsync(
        CreateSaleRequest request, string soldBy, CancellationToken ct = default)
    {
        if (request.Items is null || request.Items.Count == 0)
        {
            throw new PharmaStockException("A sale must contain at least one medicine item.", "EMPTY_SALE");
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var deductions = new List<FefoDeductionDetail>();
        var lowStockEvents = new List<StockBelowReorderEvent>();

        var sale = new Sale
        {
            InvoiceNumber = $"INV-{DateTime.UtcNow:yyyyMMddHHmmss}-{Random.Shared.Next(100, 999)}",
            CustomerName = request.CustomerName,
            PrescriptionReference = request.PrescriptionReference,
            SoldBy = soldBy,
            SaleDateUtc = DateTime.UtcNow,
            Status = SaleStatus.Completed
        };

        await _unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            decimal total = 0m;

            foreach (var line in request.Items)
            {
                var medicine = await _medicineRepo.GetByIdWithDetailsAsync(line.MedicineId, token)
                    ?? throw new PharmaStockException($"Medicine #{line.MedicineId} was not found.", "NOT_FOUND");

                var eligibleBatches = await _batchRepo.GetEligibleBatchesForMedicineAsync(line.MedicineId, today, token);
                var candidates = eligibleBatches.Select(b => new FefoBatchCandidate(
                    b.Id, b.MedicineId, b.BatchNumber, b.ExpiryDate, b.AvailableQuantity, b.SellingPrice));

                // Canonical FEFO allocation (throws InsufficientStockException if total non-expired stock is too low)
                var plan = FefoAllocator.Allocate(line.MedicineId, line.Quantity, candidates, today);

                foreach (var step in plan)
                {
                    var batch = eligibleBatches.First(b => b.Id == step.BatchId);
                    batch.AvailableQuantity -= step.DeductedQuantity;
                    _batchRepo.Update(batch);

                    decimal lineTotal = step.DeductedQuantity * step.UnitSellingPrice;
                    total += lineTotal;

                    sale.Items.Add(new SaleItem
                    {
                        MedicineId = medicine.Id,
                        BatchId = batch.Id,
                        Quantity = step.DeductedQuantity,
                        UnitPrice = step.UnitSellingPrice,
                        LineTotal = lineTotal
                    });

                    await _movementRepo.AddAsync(new StockMovement
                    {
                        MedicineId = medicine.Id,
                        BatchId = batch.Id,
                        MovementType = StockMovementType.SaleFefo,
                        QuantityDelta = -step.DeductedQuantity,
                        QuantityAfter = batch.AvailableQuantity,
                        ReferenceNumber = sale.InvoiceNumber,
                        Notes = $"FEFO sale deduction from batch {batch.BatchNumber} (exp {batch.ExpiryDate:yyyy-MM-dd})",
                        PerformedBy = soldBy
                    }, token);

                    deductions.Add(new FefoDeductionDetail(
                        batch.Id,
                        batch.BatchNumber,
                        batch.ExpiryDate,
                        step.DeductedQuantity,
                        step.UnitSellingPrice));
                }

                int remainingTotalStock = eligibleBatches.Sum(b => b.AvailableQuantity);
                if (remainingTotalStock <= medicine.ReorderLevel)
                {
                    var preferredSupplierId = medicine.MedicineSuppliers
                        .FirstOrDefault(ms => ms.IsPreferred)?.SupplierId
                        ?? medicine.MedicineSuppliers.FirstOrDefault()?.SupplierId;

                    lowStockEvents.Add(new StockBelowReorderEvent
                    {
                        MedicineId = medicine.Id,
                        MedicineName = medicine.Name,
                        Sku = medicine.Sku,
                        AvailableStock = remainingTotalStock,
                        ReorderLevel = medicine.ReorderLevel,
                        SuggestedOrderQuantity = ReorderCalculator.CalculateSuggestedQuantity(
                            remainingTotalStock, medicine.ReorderLevel, medicine.TargetStockLevel),
                        PreferredSupplierId = preferredSupplierId
                    });
                }
            }

            sale.TotalAmount = total;
            await _saleRepo.AddAsync(sale, token);
            await _unitOfWork.SaveChangesAsync(token);
        }, ct);

        foreach (var alert in lowStockEvents)
        {
            await _alertPublisher.PublishLowStockAsync(alert);
        }

        return new SaleResultDto(
            sale.Id,
            sale.InvoiceNumber,
            sale.TotalAmount,
            sale.SaleDateUtc,
            deductions);
    }

    public Task<IReadOnlyList<Sale>> GetRecentSalesAsync(int count = 50, CancellationToken ct = default)
        => _saleRepo.GetRecentWithDetailsAsync(count, ct);
}
