using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using PharmaStock.MVC.Models.ViewModels;
using PharmaStock.MVC.Repositories;
using PharmaStock.MVC.Services;
using PharmaStock.Shared.Constants;
using PharmaStock.Shared.DTOs;
using PharmaStock.Shared.Exceptions;

namespace PharmaStock.MVC.Controllers;

[Authorize(Roles = $"{Roles.Admin},{Roles.Pharmacist}")]
[Route("sales")]
public sealed class SalesController : Controller
{
    private readonly ISaleService _saleService;
    private readonly IMedicineRepository _medicineRepo;

    public SalesController(ISaleService saleService, IMedicineRepository medicineRepo)
    {
        _saleService = saleService;
        _medicineRepo = medicineRepo;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        return View(new SaleCreateViewModel
        {
            Medicines = await GetMedicineSelectListAsync(ct),
            RecentSales = await _saleService.GetRecentSalesAsync(25, ct)
        });
    }

    [HttpPost("dispense")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Dispense(SaleCreateViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            model.Medicines = await GetMedicineSelectListAsync(ct);
            model.RecentSales = await _saleService.GetRecentSalesAsync(25, ct);
            return View("Index", model);
        }

        try
        {
            var request = new CreateSaleRequest(
                model.CustomerName,
                model.PrescriptionReference,
                [new SaleLineRequest(model.MedicineId, model.Quantity)]);

            var result = await _saleService.ProcessFefoSaleAsync(
                request,
                User.Identity?.Name ?? "Pharmacist",
                ct);

            TempData["ToastSuccess"] = $"Sale {result.InvoiceNumber} completed (Total: {result.TotalAmount:C}). FEFO batches deducted.";
            return View("Index", new SaleCreateViewModel
            {
                Medicines = await GetMedicineSelectListAsync(ct),
                RecentSales = await _saleService.GetRecentSalesAsync(25, ct),
                LastSaleResult = result
            });
        }
        catch (PharmaStockException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            model.Medicines = await GetMedicineSelectListAsync(ct);
            model.RecentSales = await _saleService.GetRecentSalesAsync(25, ct);
            return View("Index", model);
        }
    }

    private async Task<IEnumerable<SelectListItem>> GetMedicineSelectListAsync(CancellationToken ct)
    {
        var meds = await _medicineRepo.GetAllWithBatchesAndSuppliersAsync(ct);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        return meds.Where(m => m.IsActive)
            .Select(m =>
            {
                int avail = m.Batches.Where(b => b.ExpiryDate > today && b.AvailableQuantity > 0).Sum(b => b.AvailableQuantity);
                return new SelectListItem($"{m.Name} ({m.Sku}) — Avail: {avail}", m.Id.ToString());
            });
    }
}
