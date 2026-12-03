using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.DurableTask;
using Microsoft.DurableTask.Client;
using Microsoft.Extensions.Logging;

namespace PharmaStock.Functions;

public sealed record PurchaseOrderWorkflowInput(int MedicineId, int SupplierId, int Quantity, string RequestedBy);

/// <summary>
/// Durable Function orchestrating a multi-step Purchase Order approval &amp; dispatch workflow.
/// </summary>
public static class PurchaseOrderWorkflowFunction
{
    [Function("PurchaseOrderOrchestration")]
    public static async Task<string> RunOrchestrator(
        [OrchestrationTrigger] TaskOrchestrationContext context)
    {
        var input = context.GetInput<PurchaseOrderWorkflowInput>()
            ?? throw new ArgumentNullException(nameof(context));

        var validated = await context.CallActivityAsync<bool>("ValidateReorderStep", input);
        if (!validated)
        {
            return "Rejected: invalid reorder parameters.";
        }

        // Human-in-the-loop approval event (with 72h timeout)
        using var cts = new CancellationTokenSource();
        var approvalTask = context.WaitForExternalEvent<bool>("ManagerApproval");
        var timeoutTask = context.CreateTimer(context.CurrentUtcDateTime.AddHours(72), cts.Token);

        var winner = await Task.WhenAny(approvalTask, timeoutTask);
        if (winner == approvalTask)
        {
            cts.Cancel();
            if (!await approvalTask)
            {
                return "Purchase Order rejected by manager.";
            }
        }
        else
        {
            return "Purchase Order approval timed out.";
        }

        var poNumber = await context.CallActivityAsync<string>("DispatchPurchaseOrderStep", input);
        await context.CallActivityAsync("NotifySupplierStep", poNumber);
        return $"Purchase Order {poNumber} dispatched and supplier notified.";
    }

    [Function("ValidateReorderStep")]
    public static bool ValidateReorder([ActivityTrigger] PurchaseOrderWorkflowInput input, FunctionContext ctx)
    {
        ctx.GetLogger("ValidateReorderStep").LogInformation("Validating reorder for Medicine #{MedicineId}", input.MedicineId);
        return input.MedicineId > 0 && input.SupplierId > 0 && input.Quantity > 0;
    }

    [Function("DispatchPurchaseOrderStep")]
    public static string DispatchPurchaseOrder([ActivityTrigger] PurchaseOrderWorkflowInput input, FunctionContext ctx)
    {
        var poNumber = $"PO-DF-{DateTime.UtcNow:yyyyMMddHHmmss}";
        ctx.GetLogger("DispatchPurchaseOrderStep").LogInformation("Created PO {PoNumber} for Supplier #{SupplierId}", poNumber, input.SupplierId);
        return poNumber;
    }

    [Function("NotifySupplierStep")]
    public static void NotifySupplier([ActivityTrigger] string poNumber, FunctionContext ctx)
    {
        ctx.GetLogger("NotifySupplierStep").LogInformation("Supplier notification queued for {PoNumber}", poNumber);
    }

    [Function("StartPurchaseOrderWorkflow")]
    public static async Task<HttpResponseData> HttpStart(
        [HttpTrigger(AuthorizationLevel.Function, "post", Route = "workflows/purchase-orders")] HttpRequestData req,
        [DurableClient] DurableTaskClient client,
        FunctionContext executionContext)
    {
        var payload = await req.ReadFromJsonAsync<PurchaseOrderWorkflowInput>()
            ?? new PurchaseOrderWorkflowInput(1, 1, 50, "System");

        string instanceId = await client.ScheduleNewOrchestrationInstanceAsync("PurchaseOrderOrchestration", payload);
        return await client.CreateCheckStatusResponseAsync(req, instanceId);
    }
}
