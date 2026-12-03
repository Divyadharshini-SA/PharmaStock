using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PharmaStock.Shared.BusinessLogic;
using PharmaStock.Shared.Constants;
using PharmaStock.Shared.DTOs;
using PharmaStock.Shared.Enums;
using PharmaStock.Shared.Events;
using PharmaStock.Shared.Exceptions;
using PharmaStock.StockService.Data;
using PharmaStock.StockService.Services;

namespace PharmaStock.StockService.Controllers;

public sealed record FefoDeductRequest(int MedicineId, int Quantity, string ReferenceNumber);

[ApiController]
[Route("api/stock")]
[Authorize]
public sealed class StockController : ControllerBase
{
    private readonly StockDbContext _db;
    private readonly IServiceBusEventPublisher _publisher;

    public StockController(StockDbContext db, IServiceBusEventPublisher publisher)
    {
        _db = db;
        _publisher = publisher;
    }

    [HttpGet("batches")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Pharmacist}")]
    public async Task<IActionResult> GetBatches([FromQuery] int? medicineId, CancellationToken ct)
    {
        var q = _db.Batches.AsNoTracking().Include(b => b.Medicine).AsQueryable();
        if (medicineId.HasValue)
        {
            q = q.Where(b => b.MedicineId == medicineId.Value);
        }
        return Ok(await q.OrderBy(b => b.ExpiryDate).ToListAsync(ct));
    }

    [HttpPost("batches")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Pharmacist}")]
    public async Task<IActionResult> AddBatch([FromBody] CreateBatchRequest req, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (req.ExpiryDate <= req.ManufacturingDate || req.ExpiryDate <= today)
        {
            return BadRequest(new { message = "Invalid expiry date." });
        }

        if (await _db.Batches.AnyAsync(b => b.MedicineId == req.MedicineId && b.BatchNumber == req.BatchNumber.Trim(), ct))
        {
            return Conflict(new { message = $"Duplicate batch number '{req.BatchNumber}'." });
        }

        var batch = new BatchEntity
        {
            MedicineId = req.MedicineId,
            SupplierId = req.SupplierId,
            BatchNumber = req.BatchNumber.Trim(),
            ManufacturingDate = req.ManufacturingDate,
            ExpiryDate = req.ExpiryDate,
            PurchasePrice = req.PurchasePrice,
            SellingPrice = req.SellingPrice,
            InitialQuantity = req.Quantity,
            AvailableQuantity = req.Quantity
        };

        _db.Batches.Add(batch);
        await _db.SaveChangesAsync(ct);

        _db.StockMovements.Add(new StockMovementEntity
        {
            MedicineId = batch.MedicineId,
            BatchId = batch.Id,
            MovementType = StockMovementType.PurchaseReceipt,
            QuantityDelta = req.Quantity,
            QuantityAfter = req.Quantity,
            ReferenceNumber = batch.BatchNumber
        });
        await _db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(GetBatches), new { medicineId = batch.MedicineId }, batch);
    }

    [HttpPost("fefo-deduct")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Pharmacist}")]
    public async Task<IActionResult> DeductFefo([FromBody] FefoDeductRequest req, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var batches = await _db.Batches
            .Where(b => b.MedicineId == req.MedicineId && b.AvailableQuantity > 0 && b.ExpiryDate > today)
            .OrderBy(b => b.ExpiryDate)
            .ThenBy(b => b.Id)
            .ToListAsync(ct);

        IReadOnlyList<FefoAllocationItem> plan;
        try
        {
            plan = FefoAllocator.Allocate(
                req.MedicineId,
                req.Quantity,
                batches.Select(b => new FefoBatchCandidate(b.Id, b.MedicineId, b.BatchNumber, b.ExpiryDate, b.AvailableQuantity, b.SellingPrice)),
                today);
        }
        catch (InsufficientStockException ex)
        {
            return BadRequest(new { errorCode = ex.ErrorCode, message = ex.Message });
        }

        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        foreach (var step in plan)
        {
            var batch = batches.First(b => b.Id == step.BatchId);
            batch.AvailableQuantity -= step.DeductedQuantity;

            _db.StockMovements.Add(new StockMovementEntity
            {
                MedicineId = req.MedicineId,
                BatchId = batch.Id,
                MovementType = StockMovementType.SaleFefo,
                QuantityDelta = -step.DeductedQuantity,
                QuantityAfter = batch.AvailableQuantity,
                ReferenceNumber = req.ReferenceNumber,
                Notes = $"FEFO deduction from {batch.BatchNumber}"
            });
        }

        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        var catalog = await _db.MedicineCatalog.AsNoTracking().FirstOrDefaultAsync(m => m.Id == req.MedicineId, ct);
        int remaining = batches.Sum(b => b.AvailableQuantity);
        if (catalog is not null && remaining <= catalog.ReorderLevel)
        {
            await _publisher.PublishStockBelowReorderAsync(new StockBelowReorderEvent
            {
                MedicineId = catalog.Id,
                MedicineName = catalog.Name,
                Sku = catalog.Sku,
                AvailableStock = remaining,
                ReorderLevel = catalog.ReorderLevel,
                SuggestedOrderQuantity = ReorderCalculator.CalculateSuggestedQuantity(
                    remaining, catalog.ReorderLevel, catalog.TargetStockLevel),
                PreferredSupplierId = catalog.PreferredSupplierId
            }, ct);
        }

        return Ok(new { deductions = plan, remainingStock = remaining });
    }

    [HttpGet("expiring")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Pharmacist}")]
    public async Task<IActionResult> GetExpiring([FromQuery] int days = 30, CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var maxDate = today.AddDays(Math.Clamp(days, 1, 365));

        var batches = await _db.Batches.AsNoTracking()
            .Include(b => b.Medicine)
            .Where(b => b.AvailableQuantity > 0 && b.ExpiryDate <= maxDate)
            .OrderBy(b => b.ExpiryDate)
            .ToListAsync(ct);

        var result = batches.Select(b => new NearExpiryReportItemDto(
            b.Id,
            b.MedicineId,
            b.Medicine?.Name ?? $"Medicine #{b.MedicineId}",
            b.BatchNumber,
            b.ExpiryDate,
            b.AvailableQuantity,
            b.SupplierName,
            b.ExpiryDate.DayNumber - today.DayNumber,
            ReorderCalculator.ClassifyExpiry(b.ExpiryDate, today)));

        return Ok(result);
    }

    [HttpGet("low-stock")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Pharmacist}")]
    public async Task<IActionResult> GetLowStock(CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var catalog = await _db.MedicineCatalog.AsNoTracking().ToListAsync(ct);
        var stockByMed = await _db.Batches.AsNoTracking()
            .Where(b => b.AvailableQuantity > 0 && b.ExpiryDate > today)
            .GroupBy(b => b.MedicineId)
            .Select(g => new { MedicineId = g.Key, Total = g.Sum(x => x.AvailableQuantity) })
            .ToDictionaryAsync(x => x.MedicineId, x => x.Total, ct);

        var low = catalog
            .Select(c =>
            {
                int avail = stockByMed.GetValueOrDefault(c.Id, 0);
                return new ReorderSuggestionDto(
                    c.Id, c.Name, c.Sku, avail, c.ReorderLevel, c.TargetStockLevel,
                    ReorderCalculator.CalculateSuggestedQuantity(avail, c.ReorderLevel, c.TargetStockLevel),
                    c.PreferredSupplierId, c.PreferredSupplierName, false);
            })
            .Where(r => r.AvailableStock <= r.ReorderLevel)
            .ToList();

        return Ok(low);
    }
}
