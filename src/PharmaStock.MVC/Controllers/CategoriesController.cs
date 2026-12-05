using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PharmaStock.MVC.Services.Gateway;
using PharmaStock.Shared.Constants;
using PharmaStock.Shared.DTOs;
using PharmaStock.Shared.Exceptions;

namespace PharmaStock.MVC.Controllers;

[Authorize(Roles = $"{Roles.Admin},{Roles.Pharmacist}")]
[Route("categories")]
public sealed class CategoriesController : Controller
{
    private readonly IPharmaGatewayClient _gateway;

    public CategoriesController(IPharmaGatewayClient gateway)
    {
        _gateway = gateway;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var list = await _gateway.GetCategoriesAsync(ct);
        return View(list);
    }

    [HttpPost("create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(string name, string? description, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            TempData["ToastError"] = "Category name is required.";
            return RedirectToAction(nameof(Index));
        }

        try
        {
            var created = await _gateway.CreateCategoryAsync(new CreateCategoryRequest(name.Trim(), description?.Trim()), ct);
            TempData["ToastSuccess"] = $"Category '{created.Name}' created via API Gateway.";
        }
        catch (PharmaStockException ex)
        {
            TempData["ToastError"] = ex.Message;
        }

        return RedirectToAction(nameof(Index));
    }
}
