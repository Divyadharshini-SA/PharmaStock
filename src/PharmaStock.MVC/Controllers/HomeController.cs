using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PharmaStock.MVC.Data;
using PharmaStock.MVC.Models.ViewModels;
using PharmaStock.MVC.Services;

namespace PharmaStock.MVC.Controllers;

public sealed class HomeController : Controller
{
    private readonly IReportService _reportService;
    private readonly IReorderService _reorderService;
    private readonly PharmaStockDbContext _db;

    public HomeController(
        IReportService reportService,
        IReorderService reorderService,
        PharmaStockDbContext db)
    {
        _reportService = reportService;
        _reorderService = reorderService;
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

        var vm = new DashboardViewModel
        {
            DatabaseConnected = true,
            Summary = await _reportService.GetDashboardSummaryAsync(ct),
            NearExpiryItems = await _reportService.GetExpiryReportAsync(30, ct),
            ReorderSuggestions = await _reorderService.GetReorderSuggestionsAsync(ct)
        };

        return View(vm);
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
