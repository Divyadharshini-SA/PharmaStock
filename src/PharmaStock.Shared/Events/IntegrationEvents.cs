namespace PharmaStock.Shared.Events;

/// <summary>
/// Event published to Azure Service Bus when a medicine's available non-expired stock
/// falls at or below its configured ReorderLevel.
/// </summary>
public sealed record StockBelowReorderEvent
{
    public Guid EventId { get; init; } = Guid.NewGuid();
    public DateTime OccurredAtUtc { get; init; } = DateTime.UtcNow;
    public int MedicineId { get; init; }
    public string MedicineName { get; init; } = string.Empty;
    public string Sku { get; init; } = string.Empty;
    public int AvailableStock { get; init; }
    public int ReorderLevel { get; init; }
    public int SuggestedOrderQuantity { get; init; }
    public int? PreferredSupplierId { get; init; }
}

/// <summary>
/// Event published when a purchase order is generated or approved.
/// </summary>
public sealed record PurchaseOrderCreatedEvent
{
    public Guid EventId { get; init; } = Guid.NewGuid();
    public DateTime OccurredAtUtc { get; init; } = DateTime.UtcNow;
    public int PurchaseOrderId { get; init; }
    public string OrderNumber { get; init; } = string.Empty;
    public int SupplierId { get; init; }
    public decimal TotalAmount { get; init; }
}

/// <summary>
/// Event emitted by the timer Azure Function for near-expiry alerts.
/// </summary>
public sealed record ExpiryAlertEvent
{
    public Guid EventId { get; init; } = Guid.NewGuid();
    public DateTime OccurredAtUtc { get; init; } = DateTime.UtcNow;
    public int BatchId { get; init; }
    public int MedicineId { get; init; }
    public string MedicineName { get; init; } = string.Empty;
    public string BatchNumber { get; init; } = string.Empty;
    public DateOnly ExpiryDate { get; init; }
    public int AvailableQuantity { get; init; }
    public int DaysRemaining { get; init; }
}
