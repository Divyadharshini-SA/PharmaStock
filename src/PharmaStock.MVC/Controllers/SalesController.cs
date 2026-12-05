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
[Route("sales")]
public sealed class SalesController : Controller
{
    private readonly IPharmaGatewayClient _gateway;

    public SalesController(IPharmaGatewayClient gateway)
    {
        _gateway = gateway;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        return View(await BuildViewModelAsync(null, ct));
    }

    [HttpPost("dispense")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Dispense(SaleCreateViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            return View("Index", await BuildViewModelAsync(null, ct));
        }

        try
        {
            var invoiceNumber = $"INV-{DateTime.UtcNow:yyyyMMddHHmmss}-{Random.Shared.Next(100, 999)}";
            var fefoRes = await _gateway.DeductFefoAsync(
                new FefoDeductApiRequest(model.MedicineId, model.Quantity, invoiceNumber), ct);

            var lines = fefoRes.Deductions.Select(d => new RecordSaleLineDto(
                model.MedicineId,
                d.BatchId,
                d.DeductedQuantity,
                d.UnitSellingPrice,
                d.DeductedQuantity * d.UnitSellingPrice)).ToList();

            var saleRecord = await _gateway.RecordSaleAsync(
                new RecordSaleApiRequest(invoiceNumber, model.CustomerName, lines), ct);

            // Trigger automatic PO via OrderService if stock fell at or below reorder level
            if (fefoRes.TriggeredLowStockAlert)
            {
                var lowStock = await _gateway.GetLowStockAsync(ct);
                var match = lowStock.FirstOrDefault(r => r.MedicineId == model.MedicineId);
                if (match is not null && match.SuggestedQuantity > 0)
                {
                    try
                    {
                        var med = await _gateway.GetMedicineByIdAsync(model.MedicineId, ct);
                        decimal unitCost = med is not null ? Math.Round(med.UnitPrice * 0.70m, 2) : 5.00m;
                        await _gateway.CreatePurchaseOrderAsync(new CreatePurchaseOrderApiRequest(
                            match.MedicineId,
                            match.PreferredSupplierId ?? 1,
                            match.SuggestedQuantity,
                            Math.Max(0.01m, unitCost),
                            $"Auto-generated reorder after sale {invoiceNumber}"), ct);
                    }
                    catch (PharmaStockException)
                    {
                        // Ignore duplicate active PO conflict cleanly
                    }
                }
            }

            var resultDto = new SaleResultDto(
                saleRecord.Id,
                saleRecord.InvoiceNumber,
                saleRecord.TotalAmount,
                saleRecord.SaleDateUtc,
                fefoRes.Deductions.Select(d => new FefoDeductionDetail(
                    d.BatchId, d.BatchNumber, d.ExpiryDate, d.DeductedQuantity, d.UnitSellingPrice)).ToList());

            TempData["ToastSuccess"] = $"Sale {resultDto.InvoiceNumber} completed via API Gateway (Total: {resultDto.TotalAmount:C}).";
            return View("Index", await BuildViewModelAsync(resultDto, ct));
        }
        catch (PharmaStockException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View("Index", await BuildViewModelAsync(null, ct));
        }
    }

    private async Task<SaleCreateViewModel> BuildViewModelAsync(SaleResultDto? lastSale, CancellationToken ct)
    {
        var medsTask = _gateway.GetMedicinesAsync(null, null, ct);
        var batchesTask = _gateway.GetBatchesAsync(null, ct);
        var salesTask = _gateway.GetSalesAsync(25, ct);
        await Task.WhenAll(medsTask, batchesTask, salesTask);

        var meds = await medsTask;
        var batches = await batchesTask;
        var sales = await salesTask;

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var availLookup = batches
            .Where(b => b.ExpiryDate > today && b.AvailableQuantity > 0)
            .GroupBy(b => b.MedicineId)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.AvailableQuantity));

        var medNames = meds.ToDictionary(m => m.Id, m => m.Name);
        var batchNumbers = batches.ToDictionary(b => b.Id, b => b.BatchNumber);

        var selectItems = meds.Where(m => m.IsActive).Select(m =>
            new SelectListItem($"{m.Name} ({m.Sku}) — Avail: {availLookup.GetValueOrDefault(m.Id, 0)}", m.Id.ToString()));

        var recentRows = sales.Select(s => new SaleHistoryRowViewModel(
            s.InvoiceNumber,
            string.IsNullOrWhiteSpace(s.CustomerName) ? "Walk-in" : s.CustomerName,
            s.TotalAmount,
            s.SaleDateUtc,
            s.Items.Select(i => $"{medNames.GetValueOrDefault(i.MedicineId, $"Med #{i.MedicineId}")} — {batchNumbers.GetValueOrDefault(i.BatchId, $"Batch #{i.BatchId}")} (x {i.Quantity})").ToList()))
            .ToList();

        return new SaleCreateViewModel
        {
            Medicines = selectItems,
            RecentSales = recentRows,
            LastSaleResult = lastSale
        };
    }
}
