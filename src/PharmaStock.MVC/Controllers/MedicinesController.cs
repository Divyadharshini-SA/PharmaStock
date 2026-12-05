using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using PharmaStock.MVC.Models.ViewModels;
using PharmaStock.MVC.Services.Gateway;
using PharmaStock.Shared.Constants;
using PharmaStock.Shared.DTOs;
using PharmaStock.Shared.Utilities;

namespace PharmaStock.MVC.Controllers;

[Authorize(Roles = $"{Roles.Admin},{Roles.Pharmacist}")]
[Route("medicines")]
public sealed class MedicinesController : Controller
{
    private readonly IPharmaGatewayClient _gateway;

    public MedicinesController(IPharmaGatewayClient gateway)
    {
        _gateway = gateway;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(string? q, int? categoryId, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(q))
        {
            HttpContext.Session.SetString("LastSearchQuery", q);
        }

        ViewBag.Query = q;
        ViewBag.CategoryId = categoryId;
        ViewBag.Categories = await GetCategorySelectListAsync(ct);

        var list = await GetMedicinesWithLiveStockAsync(q, categoryId, ct);
        return View(list);
    }

    [HttpGet("search-ajax")]
    public async Task<IActionResult> SearchAjax(string? q, int? categoryId, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(q))
        {
            HttpContext.Session.SetString("LastSearchQuery", q);
        }

        var list = await GetMedicinesWithLiveStockAsync(q, categoryId, ct);
        return Json(new { success = true, count = list.Count, items = list });
    }

    [HttpGet("details/{id:int:min(1)}")]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var med = await _gateway.GetMedicineByIdAsync(id, ct);
        if (med is null)
        {
            return NotFound();
        }

        var batches = await _gateway.GetBatchesAsync(id, ct);
        return View(new MedicineDetailsViewModel(med, batches));
    }

    [HttpGet("create")]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        return View(new MedicineFormViewModel
        {
            Categories = await GetCategorySelectListAsync(ct)
        });
    }

    [HttpPost("create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(MedicineFormViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            model.Categories = await GetCategorySelectListAsync(ct);
            return View(model);
        }

        var req = new CreateMedicineRequest(
            model.Name.Trim(),
            model.GenericName.Trim(),
            model.Sku.Trim(),
            model.CategoryId,
            model.ReorderLevel,
            model.TargetStockLevel,
            model.UnitPrice,
            model.Description?.Trim());

        var created = await _gateway.CreateMedicineAsync(req, ct);
        TempData["ToastSuccess"] = $"Medicine '{created.Name}' created via API Gateway.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("edit/{id:int:min(1)}")]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var med = await _gateway.GetMedicineByIdAsync(id, ct);
        if (med is null)
        {
            return NotFound();
        }

        return View(new MedicineFormViewModel
        {
            Id = med.Id,
            Name = med.Name,
            GenericName = med.GenericName,
            Sku = med.Sku,
            CategoryId = med.CategoryId,
            ReorderLevel = med.ReorderLevel,
            TargetStockLevel = med.TargetStockLevel,
            UnitPrice = med.UnitPrice,
            Description = med.Description,
            IsActive = med.IsActive,
            Categories = await GetCategorySelectListAsync(ct)
        });
    }

    [HttpPost("edit/{id:int:min(1)}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, MedicineFormViewModel model, CancellationToken ct)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        if (!ModelState.IsValid)
        {
            model.Categories = await GetCategorySelectListAsync(ct);
            return View(model);
        }

        var updated = await _gateway.UpdateMedicineAsync(id, new UpdateMedicineRequest(
            model.Name.Trim(),
            model.GenericName.Trim(),
            model.Sku.Trim(),
            model.CategoryId,
            model.ReorderLevel,
            model.TargetStockLevel,
            model.UnitPrice,
            model.Description?.Trim(),
            model.IsActive), ct);

        TempData["ToastSuccess"] = $"Medicine '{updated.Name}' updated via API Gateway.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("delete/{id:int:min(1)}")]
    [Authorize(Roles = Roles.Admin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await _gateway.DeleteMedicineAsync(id, ct);
        TempData["ToastSuccess"] = $"Medicine #{id} deleted.";
        return RedirectToAction(nameof(Index));
    }

    [AcceptVerbs("GET", "POST")]
    [Route("check-sku")]
    public async Task<IActionResult> IsSkuAvailable(string sku, int? id, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(sku))
        {
            return Json(true);
        }
        bool unique = await _gateway.CheckSkuUniqueAsync(sku, id, ct);
        return Json(unique);
    }

    [HttpGet("export-csv")]
    public async Task<IActionResult> ExportCsv(CancellationToken ct)
    {
        var data = await GetMedicinesWithLiveStockAsync(null, null, ct);
        string csv = CsvSerializer.Export(data);
        return File(Encoding.UTF8.GetBytes(csv), "text/csv", $"pharmastock-medicines-{DateTime.UtcNow:yyyyMMdd}.csv");
    }

    [HttpPost("import-csv")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ImportCsv(IFormFile csvFile, int defaultCategoryId, CancellationToken ct)
    {
        if (csvFile is null || csvFile.Length == 0)
        {
            TempData["ToastError"] = "Please select a non-empty CSV file.";
            return RedirectToAction(nameof(Index));
        }

        using var reader = new StreamReader(csvFile.OpenReadStream());
        string content = await reader.ReadToEndAsync(ct);
        var rows = CsvSerializer.ParseWithHeaders(content);

        int imported = 0;
        foreach (var row in rows)
        {
            if (!row.TryGetValue("Sku", out var sku) || string.IsNullOrWhiteSpace(sku)) continue;
            if (!await _gateway.CheckSkuUniqueAsync(sku, null, ct)) continue;

            await _gateway.CreateMedicineAsync(new CreateMedicineRequest(
                row.GetValueOrDefault("Name", sku),
                row.GetValueOrDefault("GenericName", row.GetValueOrDefault("Name", sku)),
                sku.Trim(),
                defaultCategoryId > 0 ? defaultCategoryId : 1,
                int.TryParse(row.GetValueOrDefault("ReorderLevel"), out var rl) ? rl : 20,
                int.TryParse(row.GetValueOrDefault("TargetStockLevel"), out var ts) ? ts : 100,
                decimal.TryParse(row.GetValueOrDefault("UnitPrice"), out var up) && up > 0 ? up : 1.00m,
                row.GetValueOrDefault("Description")), ct);
            imported++;
        }

        TempData["ToastSuccess"] = $"Imported {imported} new medicine(s) from CSV via API Gateway.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<IReadOnlyList<MedicineDto>> GetMedicinesWithLiveStockAsync(
        string? query, int? categoryId, CancellationToken ct)
    {
        var medsTask = _gateway.GetMedicinesAsync(query, categoryId, ct);
        var batchesTask = _gateway.GetBatchesAsync(null, ct);
        await Task.WhenAll(medsTask, batchesTask);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var stockLookup = (await batchesTask)
            .Where(b => b.ExpiryDate > today && b.AvailableQuantity > 0)
            .GroupBy(b => b.MedicineId)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.AvailableQuantity));

        return (await medsTask)
            .Select(m => m with { TotalAvailableStock = stockLookup.GetValueOrDefault(m.Id, 0) })
            .ToList();
    }

    private async Task<IEnumerable<SelectListItem>> GetCategorySelectListAsync(CancellationToken ct)
    {
        var cats = await _gateway.GetCategoriesAsync(ct);
        return cats.Select(c => new SelectListItem(c.Name, c.Id.ToString()));
    }
}
