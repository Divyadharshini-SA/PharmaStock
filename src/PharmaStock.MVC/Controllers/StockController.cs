using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PharmaStock.MVC.Data;
using PharmaStock.Shared.Enums;

namespace PharmaStock.MVC.Controllers;

[Authorize]
[Route("stock")]
public sealed class StockController : Controller
{
    private readonly PharmaStockDbContext _db;

    public StockController(PharmaStockDbContext db)
    {
        _db = db;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(StockMovementType? movementType, string? q, CancellationToken ct)
    {
        var items = await QueryMovementsAsync(movementType, q, ct);
        ViewBag.MovementType = movementType;
        ViewBag.Query = q;
        return View(items);
    }

    [HttpGet("filter-ajax")]
    public async Task<IActionResult> FilterAjax(StockMovementType? movementType, string? q, CancellationToken ct)
    {
        var items = await QueryMovementsAsync(movementType, q, ct);
        var dto = items.Select(sm => new
        {
            id = sm.Id,
            medicine = sm.Medicine?.Name ?? $"#{sm.MedicineId}",
            batch = sm.Batch?.BatchNumber ?? "-",
            type = sm.MovementType.ToString(),
            delta = sm.QuantityDelta,
            after = sm.QuantityAfter,
            reference = sm.ReferenceNumber ?? "-",
            performedBy = sm.PerformedBy,
            timestamp = sm.CreatedAtUtc.ToString("yyyy-MM-dd HH:mm")
        });
        return Json(new { success = true, items = dto });
    }

    private async Task<List<Models.Entities.StockMovement>> QueryMovementsAsync(
        StockMovementType? movementType, string? q, CancellationToken ct)
    {
        var query = _db.StockMovements
            .AsNoTracking()
            .Include(sm => sm.Medicine)
            .Include(sm => sm.Batch)
            .AsQueryable();

        if (movementType.HasValue)
        {
            query = query.Where(sm => sm.MovementType == movementType.Value);
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(sm =>
                (sm.Medicine != null && sm.Medicine.Name.Contains(term)) ||
                (sm.ReferenceNumber != null && sm.ReferenceNumber.Contains(term)));
        }

        return await query.OrderByDescending(sm => sm.CreatedAtUtc).Take(100).ToListAsync(ct);
    }
}
