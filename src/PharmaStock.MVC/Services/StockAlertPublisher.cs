using PharmaStock.Shared.Events;

namespace PharmaStock.MVC.Services;

/// <summary>
/// C# delegate &amp; event publisher raised whenever stock drops at or below a medicine's ReorderLevel.
/// </summary>
public delegate Task LowStockDetectedHandler(object sender, StockBelowReorderEvent alert);

public interface IStockAlertPublisher
{
    event LowStockDetectedHandler? LowStockDetected;
    Task PublishLowStockAsync(StockBelowReorderEvent alert);
}

public sealed class StockAlertPublisher : IStockAlertPublisher
{
    public event LowStockDetectedHandler? LowStockDetected;

    public async Task PublishLowStockAsync(StockBelowReorderEvent alert)
    {
        var handlers = LowStockDetected;
        if (handlers is null)
        {
            return;
        }

        foreach (LowStockDetectedHandler handler in handlers.GetInvocationList())
        {
            await handler(this, alert);
        }
    }
}
