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

[ApiController]
[Route("api/stock")]
[Authorize(Roles = $"{Roles.Admin},{Roles.Pharmacist}")]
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
    public async Task<IActionResult> GetBatches([FromQuery] int? medicineId, CancellationToken ct)
    {
        var q = _db.Batches.AsNoTracking().Include(b => b.Medicine).AsQueryable();
        if (medicineId.HasValue && medicineId.Value > 0)
        {
            q = q.Where(b => b.MedicineId == medicineId.Value);
        }

        var list = await q.OrderBy(b => b.ExpiryDate)
            .Select(b => new BatchDto(
                b.Id,
                b.MedicineId,
                b.Medicine != null ? b.Medicine.Name : $"Medicine #{b.MedicineId}",
                b.SupplierId,
                b.SupplierName,
                b.BatchNumber,
                b.ManufacturingDate,
                b.ExpiryDate,
                b.PurchasePrice,
                b.SellingPrice,
                b.InitialQuantity,
                b.AvailableQuantity))
            .ToListAsync(ct);

        return Ok(list);
    }

    [HttpGet("batches/check-number")]
    public async Task<IActionResult> CheckBatchNumber(
        [FromQuery] int medicineId, [FromQuery] string batchNumber, CancellationToken ct)
    {
        if (medicineId <= 0 || string.IsNullOrWhiteSpace(batchNumber))
        {
            return Ok(new { unique = true });
        }
        bool exists = await _db.Batches.AnyAsync(
            b => b.MedicineId == medicineId && b.BatchNumber == batchNumber.Trim(), ct);
        return Ok(new { unique = !exists });
    }

    [HttpGet("batches/available")]
    public async Task<IActionResult> GetAvailableForMedicine([FromQuery] int medicineId, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        int available = await _db.Batches
            .Where(b => b.MedicineId == medicineId && b.AvailableQuantity > 0 && b.ExpiryDate > today)
            .SumAsync(b => (int?)b.AvailableQuantity, ct) ?? 0;

        return Ok(new { medicineId, available });
    }

    [HttpPost("batches")]
    public async Task<IActionResult> AddBatch([FromBody] CreateBatchRequest req, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (req.ExpiryDate <= req.ManufacturingDate || req.ExpiryDate <= today)
        {
            return BadRequest(new { message = "Expiry date must be in the future and after manufacturing date." });
        }

        if (req.SellingPrice < req.PurchasePrice)
        {
            return BadRequest(new { message = "Selling price cannot be lower than purchase price." });
        }

        var normBatch = req.BatchNumber.Trim();
        if (await _db.Batches.AnyAsync(b => b.MedicineId == req.MedicineId && b.BatchNumber == normBatch, ct))
        {
            return Conflict(new { message = $"Duplicate batch number '{normBatch}'." });
        }

        var med = await _db.MedicineCatalog.AsNoTracking().FirstOrDefaultAsync(m => m.Id == req.MedicineId, ct);

        var batch = new BatchEntity
        {
            MedicineId = req.MedicineId,
            SupplierId = req.SupplierId,
            SupplierName = med?.PreferredSupplierName ?? $"Supplier #{req.SupplierId}",
            BatchNumber = normBatch,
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
            ReferenceNumber = batch.BatchNumber,
            Notes = $"Batch receipt ({batch.BatchNumber})"
        });
        await _db.SaveChangesAsync(ct);

        var dto = new BatchDto(
            batch.Id, batch.MedicineId, med?.Name ?? $"Medicine #{batch.MedicineId}",
            batch.SupplierId, batch.SupplierName, batch.BatchNumber,
            batch.ManufacturingDate, batch.ExpiryDate, batch.PurchasePrice, batch.SellingPrice,
            batch.InitialQuantity, batch.AvailableQuantity);

        return CreatedAtAction(nameof(GetBatches), new { medicineId = batch.MedicineId }, dto);
    }

    [HttpGet("movements")]
    public async Task<IActionResult> GetMovements(
        [FromQuery] StockMovementType? movementType, [FromQuery] string? q, CancellationToken ct)
    {
        var query = _db.StockMovements.AsNoTracking().AsQueryable();
        if (movementType.HasValue)
        {
            query = query.Where(sm => sm.MovementType == movementType.Value);
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            var matchingMedIds = await _db.MedicineCatalog
                .Where(m => m.Name.Contains(term))
                .Select(m => m.Id)
                .ToListAsync(ct);

            query = query.Where(sm =>
                matchingMedIds.Contains(sm.MedicineId) ||
                (sm.ReferenceNumber != null && sm.ReferenceNumber.Contains(term)));
        }

        var movements = await query.OrderByDescending(sm => sm.CreatedAtUtc).Take(100).ToListAsync(ct);
        var medNames = await _db.MedicineCatalog.AsNoTracking().ToDictionaryAsync(m => m.Id, m => m.Name, ct);
        var batchNums = await _db.Batches.AsNoTracking().ToDictionaryAsync(b => b.Id, b => b.BatchNumber, ct);

        var result = movements.Select(sm => new StockMovementDto(
            sm.Id,
            sm.MedicineId,
            medNames.GetValueOrDefault(sm.MedicineId, $"Medicine #{sm.MedicineId}"),
            sm.BatchId,
            sm.BatchId.HasValue ? batchNums.GetValueOrDefault(sm.BatchId.Value, "-") : "-",
            sm.MovementType,
            sm.QuantityDelta,
            sm.QuantityAfter,
            sm.ReferenceNumber,
            sm.Notes,
            sm.CreatedAtUtc)).ToList();

        return Ok(result);
    }

    [HttpPost("fefo-deduct")]
    public async Task<IActionResult> DeductFefo([FromBody] FefoDeductApiRequest req, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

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
        bool triggeredLowStock = catalog is not null && remaining <= catalog.ReorderLevel;

        if (triggeredLowStock && catalog is not null)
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

        return Ok(new FefoDeductApiResponse(plan, remaining, triggeredLowStock));
    }

    [HttpGet("expiring")]
    public async Task<IActionResult> GetExpiring([FromQuery] int days = 30, CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var maxDate = today.AddDays(Math.Clamp(days, 0, 365));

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

    [HttpGet("summary")]
    public async Task<IActionResult> GetSummary(CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var batches = await _db.Batches.AsNoTracking().ToListAsync(ct);

        int availableStock = batches.Where(b => b.ExpiryDate > today && b.AvailableQuantity > 0).Sum(b => b.AvailableQuantity);
        int nearExpiry = batches.Count(b => b.AvailableQuantity > 0 && b.ExpiryDate > today && b.ExpiryDate <= today.AddDays(30));
        int expired = batches.Count(b => b.AvailableQuantity > 0 && b.ExpiryDate <= today);

        return Ok(new StockSummaryDto(batches.Count, availableStock, nearExpiry, expired));
    }

    [HttpPost("catalog-sync")]
    public async Task<IActionResult> SyncCatalog([FromBody] CatalogSyncRequest req, CancellationToken ct)
    {
        var existing = await _db.MedicineCatalog.FirstOrDefaultAsync(m => m.Id == req.Id, ct);
        if (existing is null)
        {
            _db.MedicineCatalog.Add(new StockMedicineCatalog
            {
                Id = req.Id,
                Name = req.Name,
                Sku = req.Sku,
                ReorderLevel = req.ReorderLevel,
                TargetStockLevel = req.TargetStockLevel,
                PreferredSupplierId = req.PreferredSupplierId,
                PreferredSupplierName = req.PreferredSupplierName
            });
        }
        else
        {
            existing.Name = req.Name;
            existing.Sku = req.Sku;
            existing.ReorderLevel = req.ReorderLevel;
            existing.TargetStockLevel = req.TargetStockLevel;
            if (req.PreferredSupplierId.HasValue)
            {
                existing.PreferredSupplierId = req.PreferredSupplierId;
                existing.PreferredSupplierName = req.PreferredSupplierName;
            }
        }

        await _db.SaveChangesAsync(ct);
        return Ok();
    }
}
