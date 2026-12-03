namespace PharmaStock.Shared.Enums;

/// <summary>
/// Tracks why stock quantity changed for auditability.
/// </summary>
public enum StockMovementType
{
    PurchaseReceipt = 1,
    SaleFefo = 2,
    Adjustment = 3,
    ExpiryWriteOff = 4,
    ReturnToSupplier = 5
}

/// <summary>
/// Lifecycle statuses for a Purchase Order.
/// </summary>
public enum PurchaseOrderStatus
{
    Draft = 0,
    PendingApproval = 1,
    Approved = 2,
    Ordered = 3,
    PartiallyReceived = 4,
    Received = 5,
    Cancelled = 6
}

/// <summary>
/// Near-expiry reporting buckets.
/// </summary>
public enum ExpiryBucket
{
    Expired = 0,
    Within7Days = 7,
    Within30Days = 30,
    Within60Days = 60,
    Healthy = 999
}

/// <summary>
/// Payment or completion state of a pharmacy sale.
/// </summary>
public enum SaleStatus
{
    Completed = 1,
    Voided = 2
}
