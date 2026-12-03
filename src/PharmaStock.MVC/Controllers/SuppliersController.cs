using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PharmaStock.MVC.Models.Entities;
using PharmaStock.MVC.Repositories;
using PharmaStock.Shared.Constants;

namespace PharmaStock.MVC.Controllers;

[Authorize]
[Route("suppliers")]
public sealed class SuppliersController : Controller
{
    private readonly IRepository<Supplier> _supplierRepo;

    public SuppliersController(IRepository<Supplier> supplierRepo)
    {
        _supplierRepo = supplierRepo;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var list = await _supplierRepo.GetAllAsync(ct);
        return View(list.OrderBy(s => s.Name).ToList());
    }

    [HttpGet("create")]
    [Authorize(Roles = Roles.Admin)]
    public IActionResult Create() => View(new Supplier());

    [HttpPost("create")]
    [Authorize(Roles = Roles.Admin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Supplier model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        if (await _supplierRepo.ExistsAsync(s => s.Email == model.Email.Trim(), ct))
        {
            ModelState.AddModelError(nameof(model.Email), "A supplier with this email already exists.");
            return View(model);
        }

        await _supplierRepo.AddAsync(model, ct);
        await _supplierRepo.SaveChangesAsync(ct);
        TempData["ToastSuccess"] = $"Supplier '{model.Name}' added.";
        return RedirectToAction(nameof(Index));
    }
}
