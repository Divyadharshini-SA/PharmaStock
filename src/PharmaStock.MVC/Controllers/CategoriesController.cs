using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PharmaStock.MVC.Models.Entities;
using PharmaStock.MVC.Repositories;
using PharmaStock.Shared.Constants;

namespace PharmaStock.MVC.Controllers;

[Authorize]
[Route("categories")]
public sealed class CategoriesController : Controller
{
    private readonly IRepository<Category> _categoryRepo;

    public CategoriesController(IRepository<Category> categoryRepo)
    {
        _categoryRepo = categoryRepo;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var list = await _categoryRepo.GetAllAsync(ct);
        return View(list.OrderBy(c => c.Name).ToList());
    }

    [HttpPost("create")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Pharmacist}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(string name, string? description, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            TempData["ToastError"] = "Category name is required.";
            return RedirectToAction(nameof(Index));
        }

        if (await _categoryRepo.ExistsAsync(c => c.Name == name.Trim(), ct))
        {
            TempData["ToastError"] = $"Category '{name}' already exists.";
            return RedirectToAction(nameof(Index));
        }

        await _categoryRepo.AddAsync(new Category { Name = name.Trim(), Description = description?.Trim() }, ct);
        await _categoryRepo.SaveChangesAsync(ct);
        TempData["ToastSuccess"] = $"Category '{name.Trim()}' created.";
        return RedirectToAction(nameof(Index));
    }
}
