namespace PharmaStock.Shared.Exceptions;

/// <summary>
/// Base domain exception for PharmaStock business rule violations.
/// </summary>
public class PharmaStockException : Exception
{
    public string ErrorCode { get; }

    public PharmaStockException(string message, string errorCode = "PHARMA_ERROR")
        : base(message)
    {
        ErrorCode = errorCode;
    }
}

public sealed class InsufficientStockException : PharmaStockException
{
    public int MedicineId { get; }
    public int RequestedQuantity { get; }
    public int AvailableQuantity { get; }

    public InsufficientStockException(int medicineId, int requestedQuantity, int availableQuantity)
        : base(
            $"Insufficient non-expired stock for medicine #{medicineId}. Requested: {requestedQuantity}, Available: {availableQuantity}.",
            "INSUFFICIENT_STOCK")
    {
        MedicineId = medicineId;
        RequestedQuantity = requestedQuantity;
        AvailableQuantity = availableQuantity;
    }
}

public sealed class DuplicateBatchException : PharmaStockException
{
    public DuplicateBatchException(int medicineId, string batchNumber)
        : base($"Batch number '{batchNumber}' already exists for medicine #{medicineId}.", "DUPLICATE_BATCH")
    {
    }
}

public sealed class InvalidExpiryException : PharmaStockException
{
    public InvalidExpiryException(string message)
        : base(message, "INVALID_EXPIRY")
    {
    }
}

public sealed class DuplicateActivePurchaseOrderException : PharmaStockException
{
    public DuplicateActivePurchaseOrderException(int medicineId)
        : base($"An active purchase order already exists for medicine #{medicineId}.", "DUPLICATE_PO")
    {
    }
}
