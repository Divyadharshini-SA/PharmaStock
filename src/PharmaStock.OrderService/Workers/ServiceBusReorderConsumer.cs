using System.Text.Json;
using Azure.Messaging.ServiceBus;
using Microsoft.EntityFrameworkCore;
using PharmaStock.OrderService.Data;
using PharmaStock.Shared.Enums;
using PharmaStock.Shared.Events;

namespace PharmaStock.OrderService.Workers;

/// <summary>
/// Consumes StockBelowReorderEvent messages from Azure Service Bus and generates
/// a Purchase Order while preventing duplicate active POs for the same medicine.
/// </summary>
public sealed class ServiceBusReorderConsumer : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _config;
    private readonly ILogger<ServiceBusReorderConsumer> _logger;

    public ServiceBusReorderConsumer(
        IServiceScopeFactory scopeFactory,
        IConfiguration config,
        ILogger<ServiceBusReorderConsumer> logger)
    {
        _scopeFactory = scopeFactory;
        _config = config;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var connStr = _config["ServiceBus:ConnectionString"]
            ?? Environment.GetEnvironmentVariable("PHARMASTOCK_SERVICEBUS_CONN");
        var queueName = _config["ServiceBus:ReorderQueueName"] ?? "stock-below-reorder";

        if (string.IsNullOrWhiteSpace(connStr))
        {
            _logger.LogInformation("Azure Service Bus connection string not set; OrderService consumer idle.");
            return;
        }

        await using var client = new ServiceBusClient(connStr);
        await using var processor = client.CreateProcessor(queueName, new ServiceBusProcessorOptions
        {
            AutoCompleteMessages = false,
            MaxConcurrentCalls = 1
        });

        processor.ProcessMessageAsync += async args =>
        {
            var evt = JsonSerializer.Deserialize<StockBelowReorderEvent>(args.Message.Body.ToString());
            if (evt is not null)
            {
                await HandleReorderEventAsync(evt, args.CancellationToken);
            }
            await args.CompleteMessageAsync(args.Message, args.CancellationToken);
        };

        processor.ProcessErrorAsync += args =>
        {
            _logger.LogError(args.Exception, "Service Bus processor error on {EntityPath}", args.EntityPath);
            return Task.CompletedTask;
        };

        await processor.StartProcessingAsync(stoppingToken);

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            await processor.StopProcessingAsync();
        }
    }

    private async Task HandleReorderEventAsync(StockBelowReorderEvent evt, CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OrderDbContext>();

        var activeStatuses = new[]
        {
            PurchaseOrderStatus.Draft,
            PurchaseOrderStatus.PendingApproval,
            PurchaseOrderStatus.Approved,
            PurchaseOrderStatus.Ordered,
            PurchaseOrderStatus.PartiallyReceived
        };

        bool duplicate = await db.PurchaseOrders.AnyAsync(
            po => activeStatuses.Contains(po.Status) && po.Items.Any(i => i.MedicineId == evt.MedicineId),
            ct);

        if (duplicate)
        {
            _logger.LogInformation("Active PO already exists for Medicine #{MedicineId}; skipping.", evt.MedicineId);
            return;
        }

        var po = new PurchaseOrderEntity
        {
            OrderNumber = $"PO-SB-{DateTime.UtcNow:yyyyMMddHHmmss}-{Random.Shared.Next(100, 999)}",
            SupplierId = evt.PreferredSupplierId ?? 1,
            Status = PurchaseOrderStatus.PendingApproval,
            TotalAmount = 0m,
            Notes = $"Auto-created from Service Bus event {evt.EventId} ({evt.MedicineName}, stock={evt.AvailableStock})",
            Items =
            {
                new PurchaseOrderItemEntity
                {
                    MedicineId = evt.MedicineId,
                    OrderedQuantity = Math.Max(1, evt.SuggestedOrderQuantity),
                    UnitCost = 0m
                }
            }
        };

        db.PurchaseOrders.Add(po);
        await db.SaveChangesAsync(ct);
        _logger.LogInformation("Created Purchase Order {OrderNumber} from Service Bus event.", po.OrderNumber);
    }
}
