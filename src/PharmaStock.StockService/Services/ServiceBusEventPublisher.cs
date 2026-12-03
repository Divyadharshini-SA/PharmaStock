using System.Text.Json;
using Azure.Messaging.ServiceBus;
using PharmaStock.Shared.Events;

namespace PharmaStock.StockService.Services;

public interface IServiceBusEventPublisher
{
    Task PublishStockBelowReorderAsync(StockBelowReorderEvent evt, CancellationToken ct = default);
}

public sealed class ServiceBusEventPublisher : IServiceBusEventPublisher
{
    private readonly IConfiguration _config;
    private readonly ILogger<ServiceBusEventPublisher> _logger;

    public ServiceBusEventPublisher(IConfiguration config, ILogger<ServiceBusEventPublisher> logger)
    {
        _config = config;
        _logger = logger;
    }

    public async Task PublishStockBelowReorderAsync(StockBelowReorderEvent evt, CancellationToken ct = default)
    {
        var connStr = _config["ServiceBus:ConnectionString"]
            ?? Environment.GetEnvironmentVariable("PHARMASTOCK_SERVICEBUS_CONN");
        var queueName = _config["ServiceBus:ReorderQueueName"] ?? "stock-below-reorder";

        if (string.IsNullOrWhiteSpace(connStr))
        {
            _logger.LogInformation(
                "Azure Service Bus not configured; StockBelowReorderEvent for Medicine #{MedicineId} logged locally.",
                evt.MedicineId);
            return;
        }

        await using var client = new ServiceBusClient(connStr);
        await using var sender = client.CreateSender(queueName);
        var message = new ServiceBusMessage(JsonSerializer.Serialize(evt))
        {
            ContentType = "application/json",
            MessageId = evt.EventId.ToString(),
            Subject = nameof(StockBelowReorderEvent)
        };

        await sender.SendMessageAsync(message, ct);
        _logger.LogInformation("Published StockBelowReorderEvent {EventId} to queue {Queue}.", evt.EventId, queueName);
    }
}
