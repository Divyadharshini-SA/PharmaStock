using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using PharmaStock.MVC.Models.Entities;
using PharmaStock.MVC.Models.ViewModels;
using PharmaStock.MVC.Repositories;
using PharmaStock.MVC.Services;
using PharmaStock.Shared.Constants;

namespace PharmaStock.MVC.Controllers;

[Authorize]
[Route("medicines")]
public sealed class MedicinesController : Controller
{
    private readonly IMedicineService _medicineService;
    private readonly IRepository<Category> _categoryRepo;

    public MedicinesController(IMedicineService medicineService, IRepository<Category> categoryRepo)
    {
        _medicineService = medicineService;
        _categoryRepo = categoryRepo;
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

        var list = await _medicineService.SearchAsync(q, categoryId, ct);
        return View(list);
    }

    [HttpGet("search-ajax")]
    public async Task<IActionResult> SearchAjax(string? q, int? categoryId, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(q))
        {
            HttpContext.Session.SetString("LastSearchQuery", q);
        }

        var list = await _medicineService.SearchAsync(q, categoryId, ct);
        return Json(new { success = true, count = list.Count, items = list });
    }

    [HttpGet("details/{id:int:min(1)}")]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var med = await _medicineService.GetDetailsAsync(id, ct);
        if (med is null)
        {
            return NotFound();
        }
        return View(med);
    }

    [HttpGet("create")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Pharmacist}")]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        return View(new MedicineFormViewModel
        {
            Categories = await GetCategorySelectListAsync(ct)
        });
    }

    [HttpPost("create")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Pharmacist}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(MedicineFormViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            model.Categories = await GetCategorySelectListAsync(ct);
            return View(model);
        }

        var entity = new Medicine
        {
            Name = model.Name,
            GenericName = model.GenericName,
            Sku = model.Sku.Trim(),
            CategoryId = model.CategoryId,
            ReorderLevel = model.ReorderLevel,
            TargetStockLevel = model.TargetStockLevel,
            UnitPrice = model.UnitPrice,
            Description = model.Description,
            IsActive = model.IsActive
        };

        await _medicineService.CreateAsync(entity, ct);
        TempData["ToastSuccess"] = $"Medicine '{entity.Name}' created.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("edit/{id:int:min(1)}")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Pharmacist}")]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var med = await _medicineService.GetDetailsAsync(id, ct);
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
    [Authorize(Roles = $"{Roles.Admin},{Roles.Pharmacist}")]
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

        var med = await _medicineService.GetDetailsAsync(id, ct);
        if (med is null)
        {
            return NotFound();
        }

        med.Name = model.Name;
        med.GenericName = model.GenericName;
        med.Sku = model.Sku.Trim();
        med.CategoryId = model.CategoryId;
        med.ReorderLevel = model.ReorderLevel;
        med.TargetStockLevel = model.TargetStockLevel;
        med.UnitPrice = model.UnitPrice;
        med.Description = model.Description;
        med.IsActive = model.IsActive;

        await _medicineService.UpdateAsync(med, ct);
        TempData["ToastSuccess"] = $"Medicine '{med.Name}' updated.";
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
        bool unique = await _medicineService.IsSkuUniqueAsync(sku, id, ct);
        return Json(unique);
    }

    [HttpGet("export-csv")]
    public async Task<IActionResult> ExportCsv(CancellationToken ct)
    {
        string csv = await _medicineService.ExportCsvAsync(ct);
        return File(Encoding.UTF8.GetBytes(csv), "text/csv", $"pharmastock-medicines-{DateTime.UtcNow:yyyyMMdd}.csv");
    }

    [HttpPost("import-csv")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Pharmacist}")]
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
        int imported = await _medicineService.ImportCsvAsync(content, defaultCategoryId, ct);
        TempData["ToastSuccess"] = $"Imported {imported} new medicine(s) from CSV.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<IEnumerable<SelectListItem>> GetCategorySelectListAsync(CancellationToken ct)
    {
        var cats = await _categoryRepo.GetAllAsync(ct);
        return cats.OrderBy(c => c.Name)
                   .Select(c => new SelectListItem(c.Name, c.Id.ToString()));
    }
}
