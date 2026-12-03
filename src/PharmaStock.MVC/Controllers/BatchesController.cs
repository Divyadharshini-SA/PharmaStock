using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using PharmaStock.MVC.Models.Entities;
using PharmaStock.MVC.Models.ViewModels;
using PharmaStock.MVC.Repositories;
using PharmaStock.MVC.Services;
using PharmaStock.Shared.Constants;
using PharmaStock.Shared.DTOs;
using PharmaStock.Shared.Exceptions;

namespace PharmaStock.MVC.Controllers;

[Authorize]
[Route("batches")]
public sealed class BatchesController : Controller
{
    private readonly IBatchService _batchService;
    private readonly IMedicineRepository _medicineRepo;
    private readonly IRepository<Supplier> _supplierRepo;

    public BatchesController(
        IBatchService batchService,
        IMedicineRepository medicineRepo,
        IRepository<Supplier> supplierRepo)
    {
        _batchService = batchService;
        _medicineRepo = medicineRepo;
        _supplierRepo = supplierRepo;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(int? medicineId, CancellationToken ct)
    {
        var batches = await _batchService.GetBatchesAsync(medicineId, ct);
        ViewBag.Medicines = await GetMedicineSelectListAsync(ct);
        ViewBag.SelectedMedicineId = medicineId;
        return View(batches);
    }

    [HttpGet("create")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Pharmacist}")]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        return View(new BatchFormViewModel
        {
            Medicines = await GetMedicineSelectListAsync(ct),
            Suppliers = await GetSupplierSelectListAsync(ct)
        });
    }

    [HttpPost("create")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Pharmacist}")]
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

            await _batchService.AddBatchAsync(req, User.Identity?.Name ?? "Staff", ct);
            TempData["ToastSuccess"] = $"Batch '{model.BatchNumber}' added successfully.";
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

        bool available = await _batchService.IsBatchNumberUniqueAsync(medicineId, batchNumber, ct);
        return Json(available);
    }

    [HttpGet("check-availability")]
    public async Task<IActionResult> CheckAvailabilityAjax(int medicineId, int requestedQty = 1, CancellationToken ct = default)
    {
        if (medicineId <= 0)
        {
            return Json(new { success = false, available = 0, canFulfill = false });
        }

        int available = await _batchService.GetAvailableStockForMedicineAsync(medicineId, ct);
        return Json(new
        {
            success = true,
            medicineId,
            available,
            canFulfill = available >= requestedQty
        });
    }

    private async Task<IEnumerable<SelectListItem>> GetMedicineSelectListAsync(CancellationToken ct)
        => (await _medicineRepo.GetAllAsync(ct))
            .OrderBy(m => m.Name)
            .Select(m => new SelectListItem($"{m.Name} ({m.Sku})", m.Id.ToString()));

    private async Task<IEnumerable<SelectListItem>> GetSupplierSelectListAsync(CancellationToken ct)
        => (await _supplierRepo.GetAllAsync(ct))
            .Where(s => s.IsActive)
            .OrderBy(s => s.Name)
            .Select(s => new SelectListItem(s.Name, s.Id.ToString()));
}
