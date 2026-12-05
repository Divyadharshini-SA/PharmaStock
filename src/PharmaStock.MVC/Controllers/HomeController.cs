using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PharmaStock.MVC.Data;
using PharmaStock.MVC.Models.ViewModels;
using PharmaStock.MVC.Services.Gateway;
using PharmaStock.Shared.Constants;
using PharmaStock.Shared.DTOs;
using PharmaStock.Shared.Exceptions;

namespace PharmaStock.MVC.Controllers;

public sealed class HomeController : Controller
{
    private readonly IPharmaGatewayClient _gateway;
    private readonly PharmaStockDbContext _db;

    public HomeController(IPharmaGatewayClient gateway, PharmaStockDbContext db)
    {
        _gateway = gateway;
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        bool canConnect = false;
        try
        {
            canConnect = await _db.Database.CanConnectAsync(ct);
        }
        catch
        {
            canConnect = false;
        }

        if (!canConnect)
        {
            return View(new DashboardViewModel
            {
                DatabaseConnected = false,
                DatabaseStatusMessage = "MySQL 8.0 (127.0.0.1:3306, schema 'pharmastock') is not connected yet. Configure MySql:User and MySql:Password via 'dotnet user-secrets' and run 'dotnet dotnet-ef database update --project src/PharmaStock.MVC'."
            });
        }

        if (User.Identity?.IsAuthenticated != true)
        {
            return RedirectToAction("Login", "Account");
        }

        try
        {
            bool isStaff = User.IsInRole(Roles.Admin) || User.IsInRole(Roles.Pharmacist);
            var orderSummary = await _gateway.GetOrderSummaryAsync(ct);

            if (!isStaff)
            {
                // Supplier role sees only their own pending Purchase Orders count
                return View(new DashboardViewModel
                {
                    DatabaseConnected = true,
                    Summary = new DashboardSummaryDto(0, 0, 0, 0, 0, 0, orderSummary.PendingPurchaseOrders, 0m),
                    NearExpiryItems = [],
                    ReorderSuggestions = []
                });
            }

            var medicinesTask = _gateway.GetMedicinesAsync(null, null, ct);
            var stockSummaryTask = _gateway.GetStockSummaryAsync(ct);
            var expiringTask = _gateway.GetExpiringAsync(30, ct);
            var lowStockTask = _gateway.GetLowStockAsync(ct);

            await Task.WhenAll(medicinesTask, stockSummaryTask, expiringTask, lowStockTask);

            var meds = await medicinesTask;
            var stock = await stockSummaryTask;
            var lowStock = await lowStockTask;
            var poList = await _gateway.GetPurchaseOrdersAsync(ct);

            var activeMedIds = poList
                .Where(p => p.Status is not Shared.Enums.PurchaseOrderStatus.Received and not Shared.Enums.PurchaseOrderStatus.Cancelled)
                .SelectMany(p => p.Items.Select(i => i.MedicineId))
                .ToHashSet();

            var enrichedLowStock = lowStock.Select(r => r with { HasActivePurchaseOrder = activeMedIds.Contains(r.MedicineId) }).ToList();

            return View(new DashboardViewModel
            {
                DatabaseConnected = true,
                Summary = new DashboardSummaryDto(
                    meds.Count,
                    stock.TotalBatches,
                    stock.AvailableStock,
                    enrichedLowStock.Count,
                    stock.NearExpiry30Count,
                    stock.ExpiredCount,
                    orderSummary.PendingPurchaseOrders,
                    orderSummary.TotalSalesAmount),
                NearExpiryItems = await expiringTask,
                ReorderSuggestions = enrichedLowStock
            });
        }
        catch (PharmaStockException ex) when (ex.ErrorCode == "GATEWAY_UNAVAILABLE")
        {
            return View(new DashboardViewModel
            {
                DatabaseConnected = false,
                DatabaseStatusMessage = ex.Message
            });
        }
    }

    [HttpGet]
    [Authorize]
    public IActionResult Settings()
    {
        ViewBag.PageSize = Request.Cookies["PharmaStockPageSize"] ?? "25";
        ViewBag.LastSearch = HttpContext.Session.GetString("LastSearchQuery") ?? "(none)";
        return View();
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public IActionResult SaveSettings(int pageSize)
    {
        int clamped = Math.Clamp(pageSize, 10, 100);
        Response.Cookies.Append("PharmaStockPageSize", clamped.ToString(), new CookieOptions
        {
            HttpOnly = true,
            IsEssential = true,
            Expires = DateTimeOffset.UtcNow.AddDays(30)
        });
        TempData["ToastSuccess"] = $"Preferences saved (page size = {clamped}).";
        return RedirectToAction(nameof(Settings));
    }

    [HttpGet]
    [AllowAnonymous]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error(string? message = null)
    {
        ViewBag.ErrorMessage = message ?? "An unexpected error occurred.";
        return View();
    }
}
