using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PharmaStock.MVC.Models.ViewModels;
using PharmaStock.MVC.Services;
using PharmaStock.Shared.Constants;
using PharmaStock.Shared.Enums;

namespace PharmaStock.MVC.Controllers;

[Authorize(Roles = $"{Roles.Admin},{Roles.Pharmacist}")]
[Route("ai-assistant")]
public sealed class AiAssistantController : Controller
{
    private readonly IReportService _reportService;
    private readonly IReorderService _reorderService;
    private readonly IWebHostEnvironment _env;

    public AiAssistantController(
        IReportService reportService,
        IReorderService reorderService,
        IWebHostEnvironment env)
    {
        _reportService = reportService;
        _reorderService = reorderService;
        _env = env;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var model = await BuildAnalysisAsync("Which medicines expire this month and what should we reorder?", ct);
        return View(model);
    }

    [HttpPost("ask")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Ask(string question, CancellationToken ct)
    {
        var q = string.IsNullOrWhiteSpace(question)
            ? "Which medicines expire this month and what should we reorder?"
            : question.Trim();

        var model = await BuildAnalysisAsync(q, ct);
        return View("Index", model);
    }

    /// <summary>
    /// Responsible AI guardrail: Purchase Orders are NEVER auto-created by the AI prompt alone;
    /// an authorized staff member must explicitly confirm.
    /// </summary>
    [HttpPost("confirm-reorder")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmReorder(int medicineId, CancellationToken ct)
    {
        var po = await _reorderService.TryAutoGeneratePurchaseOrderAsync(
            medicineId,
            $"{User.Identity?.Name ?? "Staff"} (AI Confirmed)",
            ct);

        TempData["ToastSuccess"] = po is not null
            ? $"Confirmed: Purchase Order {po.OrderNumber} created."
            : "No purchase order created (stock may already be sufficient or an active PO already exists).";

        return RedirectToAction(nameof(Index));
    }

    private async Task<AiAssistantViewModel> BuildAnalysisAsync(string question, CancellationToken ct)
    {
        var expiryItems = await _reportService.GetExpiryReportAsync(30, ct);
        var reorders = await _reorderService.GetReorderSuggestionsAsync(ct);

        var thisMonth = expiryItems
            .Where(e => e.Bucket is ExpiryBucket.Expired or ExpiryBucket.Within7Days or ExpiryBucket.Within30Days)
            .ToList();

        var sb = new StringBuilder();
        sb.AppendLine($"### Analysis for: \"{question}\"");
        sb.AppendLine();
        sb.AppendLine($"- **Expiring within 30 days / Expired:** {thisMonth.Count} batch(es).");
        foreach (var item in thisMonth)
        {
            sb.AppendLine($"  - **{item.MedicineName}** (Batch `{item.BatchNumber}`): {item.AvailableQuantity} units, expires `{item.ExpiryDate:yyyy-MM-dd}` ({item.Bucket}).");
        }

        sb.AppendLine();
        sb.AppendLine($"- **Low-Stock Medicines Requiring Reorder:** {reorders.Count} medicine(s).");
        foreach (var r in reorders)
        {
            sb.AppendLine($"  - **{r.MedicineName}** (`{r.Sku}`): Available `{r.AvailableStock}` ≤ Reorder `{r.ReorderLevel}` → Suggested order: **{r.SuggestedQuantity}** units.");
        }

        var citations = DiscoverRagCitations();

        return new AiAssistantViewModel
        {
            Question = question,
            AnswerMarkdown = sb.ToString(),
            ExpiringThisMonth = thisMonth,
            ReorderSuggestions = reorders,
            GroundedPolicyCitations = citations,
            RequirePurchaseOrderConfirmation = reorders.Any(r => !r.HasActivePurchaseOrder)
        };
    }

    private IReadOnlyList<string> DiscoverRagCitations()
    {
        var ragDir = Path.GetFullPath(Path.Combine(_env.ContentRootPath, "..", "..", "ai-agent", "RAG", "documents"));
        if (!Directory.Exists(ragDir))
        {
            return ["Pharmacy Expiry & FEFO Policy (SOP-01)", "Automated Reorder Guidelines (SOP-02)"];
        }

        return Directory.GetFiles(ragDir, "*.md")
            .Select(Path.GetFileName)
            .Where(n => n is not null)
            .Cast<string>()
            .ToList();
    }
}
