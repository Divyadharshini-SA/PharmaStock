using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PharmaStock.MVC.Services;

namespace PharmaStock.MVC.Controllers;

[Authorize]
[Route("reports")]
public sealed class ReportsController : Controller
{
    private readonly IReportService _reportService;
    private readonly IReorderService _reorderService;

    public ReportsController(IReportService reportService, IReorderService reorderService)
    {
        _reportService = reportService;
        _reorderService = reorderService;
    }

    /// <summary>
    /// Attribute routes with explicit integer range constraints (0..365 days; 0 = expired only).
    /// </summary>
    [HttpGet("expiry/{days:int:range(0,365)?}")]
    [HttpGet("/expiry-window/{days:int:range(0,365)}")]
    public async Task<IActionResult> Expiry(int? days, CancellationToken ct)
    {
        int window = days ?? 60;
        HttpContext.Session.SetInt32("LastExpiryWindowDays", window);
        ViewBag.DaysWindow = window;
        var report = await _reportService.GetExpiryReportAsync(window, ct);
        return View(report);
    }

    [HttpGet("stock")]
    public async Task<IActionResult> Stock(CancellationToken ct)
    {
        ViewBag.Summary = await _reportService.GetDashboardSummaryAsync(ct);
        var suggestions = await _reorderService.GetReorderSuggestionsAsync(ct);
        return View(suggestions);
    }
}
