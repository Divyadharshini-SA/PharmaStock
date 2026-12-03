using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using PharmaStock.MVC.Models.Entities;
using PharmaStock.MVC.Models.ViewModels;
using PharmaStock.MVC.Repositories;
using PharmaStock.MVC.Services;
using PharmaStock.Shared.Constants;
using PharmaStock.Shared.Enums;
using PharmaStock.Shared.Exceptions;

namespace PharmaStock.MVC.Controllers;

[Authorize]
[Route("purchase-orders")]
public sealed class PurchaseOrdersController : Controller
{
    private readonly IPurchaseOrderRepository _poRepo;
    private readonly IReorderService _reorderService;
    private readonly IMedicineRepository _medicineRepo;
    private readonly IRepository<Supplier> _supplierRepo;

    public PurchaseOrdersController(
        IPurchaseOrderRepository poRepo,
        IReorderService reorderService,
        IMedicineRepository medicineRepo,
        IRepository<Supplier> supplierRepo)
    {
        _poRepo = poRepo;
        _reorderService = reorderService;
        _medicineRepo = medicineRepo;
        _supplierRepo = supplierRepo;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var orders = await _poRepo.GetAllWithDetailsAsync(null, ct);
        ViewBag.Suggestions = await _reorderService.GetReorderSuggestionsAsync(ct);
        return View(orders);
    }

    [HttpGet("create")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Pharmacist}")]
    public async Task<IActionResult> Create(int? medicineId, int? supplierId, int? quantity, CancellationToken ct)
    {
        return View(new PurchaseOrderCreateViewModel
        {
            MedicineId = medicineId ?? 0,
            SupplierId = supplierId ?? 0,
            Quantity = quantity ?? 50,
            Medicines = (await _medicineRepo.GetAllAsync(ct)).OrderBy(m => m.Name)
                .Select(m => new SelectListItem($"{m.Name} ({m.Sku})", m.Id.ToString())),
            Suppliers = (await _supplierRepo.GetAllAsync(ct)).OrderBy(s => s.Name)
                .Select(s => new SelectListItem(s.Name, s.Id.ToString()))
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
            var po = await _reorderService.GeneratePurchaseOrderAsync(
                model.MedicineId,
                model.SupplierId,
                model.Quantity,
                User.Identity?.Name ?? "Staff",
                model.Notes,
                ct);

            TempData["ToastSuccess"] = $"Purchase Order {po.OrderNumber} created.";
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
        var po = await _poRepo.GetByIdAsync(id, ct);
        if (po is null)
        {
            return NotFound();
        }

        po.Status = PurchaseOrderStatus.Approved;
        po.ApprovedBy = User.Identity?.Name ?? "Admin";
        _poRepo.Update(po);
        await _poRepo.SaveChangesAsync(ct);

        TempData["ToastSuccess"] = $"Purchase Order {po.OrderNumber} approved.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("receive/{id:int:min(1)}")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Pharmacist}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Receive(int id, CancellationToken ct)
    {
        await _reorderService.ReceivePurchaseOrderAsync(id, User.Identity?.Name ?? "Staff", ct);
        TempData["ToastSuccess"] = "Purchase Order received and stock batch created.";
        return RedirectToAction(nameof(Index));
    }
}
