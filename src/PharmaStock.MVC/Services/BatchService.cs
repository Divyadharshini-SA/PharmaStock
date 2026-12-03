using PharmaStock.MVC.Models.Entities;
using PharmaStock.MVC.Repositories;
using PharmaStock.Shared.DTOs;
using PharmaStock.Shared.Enums;
using PharmaStock.Shared.Exceptions;

namespace PharmaStock.MVC.Services;

public interface IBatchService
{
    Task<IReadOnlyList<BatchDto>> GetBatchesAsync(int? medicineId = null, CancellationToken ct = default);
    Task<Batch> AddBatchAsync(CreateBatchRequest request, string performedBy, CancellationToken ct = default);
    Task<bool> IsBatchNumberUniqueAsync(int medicineId, string batchNumber, CancellationToken ct = default);
    Task<int> GetAvailableStockForMedicineAsync(int medicineId, CancellationToken ct = default);
}

public sealed class BatchService : IBatchService
{
    private readonly IBatchRepository _batchRepo;
    private readonly IMedicineRepository _medicineRepo;
    private readonly IRepository<StockMovement> _movementRepo;
    private readonly IUnitOfWork _unitOfWork;

    public BatchService(
        IBatchRepository batchRepo,
        IMedicineRepository medicineRepo,
        IRepository<StockMovement> movementRepo,
        IUnitOfWork unitOfWork)
    {
        _batchRepo = batchRepo;
        _medicineRepo = medicineRepo;
        _movementRepo = movementRepo;
        _unitOfWork = unitOfWork;
    }

    public async Task<IReadOnlyList<BatchDto>> GetBatchesAsync(int? medicineId = null, CancellationToken ct = default)
    {
        var batches = await _batchRepo.GetAllWithDetailsAsync(medicineId, ct);
        return batches.Select(b => new BatchDto(
            b.Id,
            b.MedicineId,
            b.Medicine?.Name ?? $"Medicine #{b.MedicineId}",
            b.SupplierId,
            b.Supplier?.Name ?? $"Supplier #{b.SupplierId}",
            b.BatchNumber,
            b.ManufacturingDate,
            b.ExpiryDate,
            b.PurchasePrice,
            b.SellingPrice,
            b.InitialQuantity,
            b.AvailableQuantity)).ToList();
    }

    public async Task<Batch> AddBatchAsync(CreateBatchRequest request, string performedBy, CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (request.ExpiryDate <= request.ManufacturingDate)
        {
            throw new InvalidExpiryException("Expiry date must be strictly after manufacturing date.");
        }

        if (request.ExpiryDate <= today)
        {
            throw new InvalidExpiryException("Cannot add an already expired batch.");
        }

        if (request.Quantity <= 0)
        {
            throw new PharmaStockException("Batch quantity must be greater than zero.", "INVALID_QUANTITY");
        }

        var medicine = await _medicineRepo.GetByIdAsync(request.MedicineId, ct)
            ?? throw new PharmaStockException($"Medicine #{request.MedicineId} was not found.", "NOT_FOUND");

        var normalizedBatch = request.BatchNumber.Trim();
        if (await _batchRepo.BatchExistsAsync(request.MedicineId, normalizedBatch, ct))
        {
            throw new DuplicateBatchException(request.MedicineId, normalizedBatch);
        }

        var batch = new Batch
        {
            MedicineId = request.MedicineId,
            SupplierId = request.SupplierId,
            BatchNumber = normalizedBatch,
            ManufacturingDate = request.ManufacturingDate,
            ExpiryDate = request.ExpiryDate,
            PurchasePrice = request.PurchasePrice,
            SellingPrice = request.SellingPrice,
            InitialQuantity = request.Quantity,
            AvailableQuantity = request.Quantity
        };

        await _unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            await _batchRepo.AddAsync(batch, token);
            await _unitOfWork.SaveChangesAsync(token);

            await _movementRepo.AddAsync(new StockMovement
            {
                MedicineId = medicine.Id,
                BatchId = batch.Id,
                MovementType = StockMovementType.PurchaseReceipt,
                QuantityDelta = request.Quantity,
                QuantityAfter = request.Quantity,
                ReferenceNumber = normalizedBatch,
                Notes = $"Initial batch receipt ({normalizedBatch})",
                PerformedBy = performedBy
            }, token);

            await _unitOfWork.SaveChangesAsync(token);
        }, ct);

        return batch;
    }

    public async Task<bool> IsBatchNumberUniqueAsync(int medicineId, string batchNumber, CancellationToken ct = default)
        => !await _batchRepo.BatchExistsAsync(medicineId, batchNumber.Trim(), ct);

    public async Task<int> GetAvailableStockForMedicineAsync(int medicineId, CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var batches = await _batchRepo.GetEligibleBatchesForMedicineAsync(medicineId, today, ct);
        return batches.Sum(b => b.AvailableQuantity);
    }
}
