using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PharmaStock.MVC.Models.ViewModels;
using PharmaStock.MVC.Services.Gateway;
using PharmaStock.Shared.Constants;
using PharmaStock.Shared.DTOs;
using PharmaStock.Shared.Enums;
using PharmaStock.Shared.Exceptions;

namespace PharmaStock.MVC.Controllers;

[Authorize(Roles = $"{Roles.Admin},{Roles.Pharmacist}")]
[Route("ai-assistant")]
public sealed class AiAssistantController : Controller
{
    private readonly IPharmaGatewayClient _gateway;
    private readonly IWebHostEnvironment _env;

    public AiAssistantController(IPharmaGatewayClient gateway, IWebHostEnvironment env)
    {
        _gateway = gateway;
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
        var lowStock = await _gateway.GetLowStockAsync(ct);
        var match = lowStock.FirstOrDefault(r => r.MedicineId == medicineId);
        if (match is null || match.SuggestedQuantity <= 0)
        {
            TempData["ToastInfo"] = "Stock is already above reorder level.";
            return RedirectToAction(nameof(Index));
        }

        try
        {
            var med = await _gateway.GetMedicineByIdAsync(medicineId, ct);
            decimal unitCost = med is not null ? Math.Round(med.UnitPrice * 0.70m, 2) : 5.00m;

            var po = await _gateway.CreatePurchaseOrderAsync(new CreatePurchaseOrderApiRequest(
                medicineId,
                match.PreferredSupplierId ?? 1,
                match.SuggestedQuantity,
                Math.Max(0.01m, unitCost),
                $"AI Confirmed reorder by {User.Identity?.Name ?? "Staff"}"), ct);

            TempData["ToastSuccess"] = $"Confirmed: Purchase Order {po.OrderNumber} created via API Gateway.";
        }
        catch (PharmaStockException ex)
        {
            TempData["ToastError"] = ex.Message;
        }

        return RedirectToAction(nameof(Index));
    }

    private async Task<AiAssistantViewModel> BuildAnalysisAsync(string question, CancellationToken ct)
    {
        var expiryItems = await _gateway.GetExpiringAsync(30, ct);
        var lowStock = await _gateway.GetLowStockAsync(ct);
        var pos = await _gateway.GetPurchaseOrdersAsync(ct);

        var activeMedIds = pos
            .Where(p => p.Status is not PurchaseOrderStatus.Received and not PurchaseOrderStatus.Cancelled)
            .SelectMany(p => p.Items.Select(i => i.MedicineId))
            .ToHashSet();

        var reorders = lowStock
            .Select(r => r with { HasActivePurchaseOrder = activeMedIds.Contains(r.MedicineId) })
            .ToList();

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

        return new AiAssistantViewModel
        {
            Question = question,
            AnswerMarkdown = sb.ToString(),
            ExpiringThisMonth = thisMonth,
            ReorderSuggestions = reorders,
            GroundedPolicyCitations = DiscoverRagCitations(),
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
