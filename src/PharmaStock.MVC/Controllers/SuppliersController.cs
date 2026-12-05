using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PharmaStock.MVC.Models.Entities;
using PharmaStock.MVC.Services.Gateway;
using PharmaStock.Shared.Constants;
using PharmaStock.Shared.DTOs;
using PharmaStock.Shared.Exceptions;

namespace PharmaStock.MVC.Controllers;

[Authorize(Roles = $"{Roles.Admin},{Roles.Pharmacist}")]
[Route("suppliers")]
public sealed class SuppliersController : Controller
{
    private readonly IPharmaGatewayClient _gateway;

    public SuppliersController(IPharmaGatewayClient gateway)
    {
        _gateway = gateway;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var list = await _gateway.GetSuppliersAsync(ct);
        return View(list);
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

        try
        {
            var created = await _gateway.CreateSupplierAsync(new CreateSupplierRequest(
                model.Name, model.ContactPerson, model.Email, model.Phone, model.Address, model.LeadTimeDays), ct);
            TempData["ToastSuccess"] = $"Supplier '{created.Name}' added via API Gateway.";
            return RedirectToAction(nameof(Index));
        }
        catch (PharmaStockException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(model);
        }
    }
}
