using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using PharmaStock.MVC.Models.ViewModels;
using PharmaStock.MVC.Services.Gateway;
using PharmaStock.Shared.Constants;
using PharmaStock.Shared.DTOs;
using PharmaStock.Shared.Enums;
using PharmaStock.Shared.Exceptions;

namespace PharmaStock.MVC.Controllers;

[Authorize]
[Route("purchase-orders")]
public sealed class PurchaseOrdersController : Controller
{
    private readonly IPharmaGatewayClient _gateway;

    public PurchaseOrdersController(IPharmaGatewayClient gateway)
    {
        _gateway = gateway;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var orders = await _gateway.GetPurchaseOrdersAsync(ct);

        bool isStaff = User.IsInRole(Roles.Admin) || User.IsInRole(Roles.Pharmacist);
        Dictionary<int, string> medNames = new();
        Dictionary<int, string> supNames = new();
        IReadOnlyList<ReorderSuggestionDto> suggestions = [];

        if (isStaff)
        {
            var meds = await _gateway.GetMedicinesAsync(null, null, ct);
            var sups = await _gateway.GetSuppliersAsync(ct);
            medNames = meds.ToDictionary(m => m.Id, m => m.Name);
            supNames = sups.ToDictionary(s => s.Id, s => s.Name);

            var activeMedIds = orders
                .Where(p => p.Status is not PurchaseOrderStatus.Received and not PurchaseOrderStatus.Cancelled)
                .SelectMany(p => p.Items.Select(i => i.MedicineId))
                .ToHashSet();

            suggestions = (await _gateway.GetLowStockAsync(ct))
                .Select(s => s with { HasActivePurchaseOrder = activeMedIds.Contains(s.MedicineId) })
                .ToList();
        }

        ViewBag.Suggestions = suggestions;

        var rows = orders.Select(po => new PurchaseOrderRowViewModel(
            po.Id,
            po.OrderNumber,
            po.SupplierId,
            supNames.GetValueOrDefault(po.SupplierId, $"Supplier #{po.SupplierId}"),
            po.Status,
            po.TotalAmount,
            po.Notes,
            po.CreatedAtUtc,
            po.Items.Select(i => new PurchaseOrderItemRowViewModel(
                i.MedicineId,
                medNames.GetValueOrDefault(i.MedicineId, $"Medicine #{i.MedicineId}"),
                i.OrderedQuantity,
                i.ReceivedQuantity,
                i.UnitCost)).ToList()))
            .ToList();

        return View(rows);
    }

    [HttpGet("create")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Pharmacist}")]
    public async Task<IActionResult> Create(int? medicineId, int? supplierId, int? quantity, CancellationToken ct)
    {
        var meds = await _gateway.GetMedicinesAsync(null, null, ct);
        var sups = await _gateway.GetSuppliersAsync(ct);

        return View(new PurchaseOrderCreateViewModel
        {
            MedicineId = medicineId ?? 0,
            SupplierId = supplierId ?? 0,
            Quantity = quantity ?? 50,
            Medicines = meds.Select(m => new SelectListItem($"{m.Name} ({m.Sku})", m.Id.ToString())),
            Suppliers = sups.Select(s => new SelectListItem(s.Name, s.Id.ToString()))
        });
    }

    [HttpPost("create")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Pharmacist}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(PurchaseOrderCreateViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        try
        {
            var med = await _gateway.GetMedicineByIdAsync(model.MedicineId, ct);
            decimal unitCost = med is not null ? Math.Round(med.UnitPrice * 0.70m, 2) : 5.00m;

            var po = await _gateway.CreatePurchaseOrderAsync(new CreatePurchaseOrderApiRequest(
                model.MedicineId,
                model.SupplierId,
                model.Quantity,
                Math.Max(0.01m, unitCost),
                model.Notes), ct);

            TempData["ToastSuccess"] = $"Purchase Order {po.OrderNumber} created via API Gateway.";
            return RedirectToAction(nameof(Index));
        }
        catch (PharmaStockException ex)
        {
            TempData["ToastError"] = ex.Message;
            return RedirectToAction(nameof(Index));
        }
    }

    [HttpPost("approve/{id:int:min(1)}")]
    [Authorize(Roles = Roles.Admin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(int id, CancellationToken ct)
    {
        var po = await _gateway.ApprovePurchaseOrderAsync(id, ct);
        TempData["ToastSuccess"] = $"Purchase Order {po.OrderNumber} approved via API Gateway.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("receive/{id:int:min(1)}")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Pharmacist}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Receive(int id, CancellationToken ct)
    {
        var po = await _gateway.ReceivePurchaseOrderAsync(id, ct);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        foreach (var item in po.Items)
        {
            var med = await _gateway.GetMedicineByIdAsync(item.MedicineId, ct);
            decimal unitCost = item.UnitCost > 0 ? item.UnitCost : 5.00m;
            decimal selling = med?.UnitPrice ?? Math.Round(unitCost * 1.3m, 2);

            await _gateway.AddBatchAsync(new CreateBatchRequest(
                item.MedicineId,
                po.SupplierId,
                $"RCV-{po.Id}-{item.MedicineId}-{DateTime.UtcNow:HHmmss}",
                today.AddDays(-7),
                today.AddMonths(18),
                unitCost,
                Math.Max(unitCost, selling),
                item.OrderedQuantity), ct);
        }

        TempData["ToastSuccess"] = $"Purchase Order {po.OrderNumber} received and stock batch added via API Gateway.";
        return RedirectToAction(nameof(Index));
    }
}
