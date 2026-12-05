using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using PharmaStock.MVC.Models.ViewModels;
using PharmaStock.MVC.Services.Gateway;
using PharmaStock.Shared.Constants;
using PharmaStock.Shared.DTOs;
using PharmaStock.Shared.Exceptions;

namespace PharmaStock.MVC.Controllers;

[Authorize(Roles = $"{Roles.Admin},{Roles.Pharmacist}")]
[Route("batches")]
public sealed class BatchesController : Controller
{
    private readonly IPharmaGatewayClient _gateway;

    public BatchesController(IPharmaGatewayClient gateway)
    {
        _gateway = gateway;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(int? medicineId, CancellationToken ct)
    {
        var batches = await _gateway.GetBatchesAsync(medicineId, ct);
        ViewBag.Medicines = await GetMedicineSelectListAsync(ct);
        ViewBag.SelectedMedicineId = medicineId;
        return View(batches);
    }

    [HttpGet("create")]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        return View(new BatchFormViewModel
        {
            Medicines = await GetMedicineSelectListAsync(ct),
            Suppliers = await GetSupplierSelectListAsync(ct)
        });
    }

    [HttpPost("create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(BatchFormViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            model.Medicines = await GetMedicineSelectListAsync(ct);
            model.Suppliers = await GetSupplierSelectListAsync(ct);
            return View(model);
        }

        try
        {
            var req = new CreateBatchRequest(
                model.MedicineId,
                model.SupplierId,
                model.BatchNumber,
                model.ManufacturingDate,
                model.ExpiryDate,
                model.PurchasePrice,
                model.SellingPrice,
                model.Quantity);

            await _gateway.AddBatchAsync(req, ct);
            TempData["ToastSuccess"] = $"Batch '{model.BatchNumber}' added via API Gateway.";
            return RedirectToAction(nameof(Index));
        }
        catch (PharmaStockException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            model.Medicines = await GetMedicineSelectListAsync(ct);
            model.Suppliers = await GetSupplierSelectListAsync(ct);
            return View(model);
        }
    }

    [AcceptVerbs("GET", "POST")]
    [Route("check-batch-number")]
    public async Task<IActionResult> IsBatchNumberAvailable(string batchNumber, int medicineId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(batchNumber) || medicineId <= 0)
        {
            return Json(true);
        }

        bool available = await _gateway.CheckBatchNumberUniqueAsync(medicineId, batchNumber, ct);
        return Json(available);
    }

    [HttpGet("check-availability")]
    public async Task<IActionResult> CheckAvailabilityAjax(int medicineId, int requestedQty = 1, CancellationToken ct = default)
    {
        if (medicineId <= 0)
        {
            return Json(new { success = false, available = 0, canFulfill = false });
        }

        int available = await _gateway.GetAvailableStockForMedicineAsync(medicineId, ct);
        return Json(new
        {
            success = true,
            medicineId,
            available,
            canFulfill = available >= requestedQty
        });
    }

    private async Task<IEnumerable<SelectListItem>> GetMedicineSelectListAsync(CancellationToken ct)
        => (await _gateway.GetMedicinesAsync(null, null, ct))
            .Select(m => new SelectListItem($"{m.Name} ({m.Sku})", m.Id.ToString()));

    private async Task<IEnumerable<SelectListItem>> GetSupplierSelectListAsync(CancellationToken ct)
        => (await _gateway.GetSuppliersAsync(ct))
            .Where(s => s.IsActive)
            .Select(s => new SelectListItem(s.Name, s.Id.ToString()));
}
