using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PharmaStock.MVC.Services.Gateway;
using PharmaStock.Shared.Constants;
using PharmaStock.Shared.DTOs;
using PharmaStock.Shared.Enums;

namespace PharmaStock.MVC.Controllers;

[Authorize(Roles = $"{Roles.Admin},{Roles.Pharmacist}")]
[Route("reports")]
public sealed class ReportsController : Controller
{
    private readonly IPharmaGatewayClient _gateway;

    public ReportsController(IPharmaGatewayClient gateway)
    {
        _gateway = gateway;
    }

    /// <summary>
    /// Attribute routes with explicit integer range constraints (0..365 days; 0 = expired only).
    /// </summary>
    [HttpGet("expiry/{days:int:range(0,365)?}")]
    [HttpGet("/expiry-window/{days:int:range(0,365)}")]
    public async Task<IActionResult> Expiry(int? days, CancellationToken ct)
    {
        int window = days ?? 60;
        HttpContext.Session.SetInt32("LastExpiryWindowDays", window);
        ViewBag.DaysWindow = window;
        var report = await _gateway.GetExpiringAsync(window, ct);
        return View(report);
    }

    [HttpGet("stock")]
    public async Task<IActionResult> Stock(CancellationToken ct)
    {
        var medsTask = _gateway.GetMedicinesAsync(null, null, ct);
        var stockTask = _gateway.GetStockSummaryAsync(ct);
        var orderTask = _gateway.GetOrderSummaryAsync(ct);
        var lowStockTask = _gateway.GetLowStockAsync(ct);
        var poTask = _gateway.GetPurchaseOrdersAsync(ct);

        await Task.WhenAll(medsTask, stockTask, orderTask, lowStockTask, poTask);

        var meds = await medsTask;
        var stock = await stockTask;
        var order = await orderTask;
        var lowStock = await lowStockTask;
        var pos = await poTask;

        var activeMedIds = pos
            .Where(p => p.Status is not PurchaseOrderStatus.Received and not PurchaseOrderStatus.Cancelled)
            .SelectMany(p => p.Items.Select(i => i.MedicineId))
            .ToHashSet();

        var suggestions = lowStock
            .Select(s => s with { HasActivePurchaseOrder = activeMedIds.Contains(s.MedicineId) })
            .ToList();

        ViewBag.Summary = new DashboardSummaryDto(
            meds.Count,
            stock.TotalBatches,
            stock.AvailableStock,
            suggestions.Count,
            stock.NearExpiry30Count,
            stock.ExpiredCount,
            order.PendingPurchaseOrders,
            order.TotalSalesAmount);

        return View(suggestions);
    }
}
