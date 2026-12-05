using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PharmaStock.MVC.Services.Gateway;
using PharmaStock.Shared.Constants;
using PharmaStock.Shared.Enums;

namespace PharmaStock.MVC.Controllers;

[Authorize(Roles = $"{Roles.Admin},{Roles.Pharmacist}")]
[Route("stock")]
public sealed class StockController : Controller
{
    private readonly IPharmaGatewayClient _gateway;

    public StockController(IPharmaGatewayClient gateway)
    {
        _gateway = gateway;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(StockMovementType? movementType, string? q, CancellationToken ct)
    {
        var items = await _gateway.GetStockMovementsAsync(movementType, q, ct);
        ViewBag.MovementType = movementType;
        ViewBag.Query = q;
        return View(items);
    }

    [HttpGet("filter-ajax")]
    public async Task<IActionResult> FilterAjax(StockMovementType? movementType, string? q, CancellationToken ct)
    {
        var items = await _gateway.GetStockMovementsAsync(movementType, q, ct);
        var dto = items.Select(sm => new
        {
            id = sm.Id,
            medicine = sm.MedicineName,
            batch = sm.BatchNumber ?? "-",
            type = sm.MovementType.ToString(),
            delta = sm.QuantityDelta,
            after = sm.QuantityAfter,
            reference = sm.ReferenceNumber ?? "-",
            performedBy = "Staff",
            timestamp = sm.CreatedAtUtc.ToString("yyyy-MM-dd HH:mm")
        });
        return Json(new { success = true, items = dto });
    }
}
