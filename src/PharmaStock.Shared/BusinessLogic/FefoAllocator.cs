using PharmaStock.Shared.Exceptions;

namespace PharmaStock.Shared.BusinessLogic;

/// <summary>
/// Lightweight batch projection consumed by the shared FEFO allocation engine.
/// </summary>
public sealed record FefoBatchCandidate(
    int BatchId,
    int MedicineId,
    string BatchNumber,
    DateOnly ExpiryDate,
    int AvailableQuantity,
    decimal SellingPrice);

/// <summary>
/// Single batch deduction computed by FEFO allocation.
/// </summary>
public sealed record FefoAllocationItem(
    int BatchId,
    string BatchNumber,
    DateOnly ExpiryDate,
    int DeductedQuantity,
    decimal UnitSellingPrice);

/// <summary>
/// Shared First-Expiry-First-Out (FEFO) batch allocator used by both MVC and StockService
/// so batch deduction rules live in one canonical place.
/// </summary>
public static class FefoAllocator
{
    /// <summary>
    /// Computes an atomic FEFO deduction plan across eligible batches.
    /// Rules:
    /// 1. Filter to the requested medicine.
    /// 2. Ignore expired batches (ExpiryDate &lt;= asOfDate) and empty batches (AvailableQuantity &lt;= 0).
    /// 3. Sort ascending by ExpiryDate, then BatchId for deterministic tie-breaking.
    /// 4. Allocate sequentially until requestedQuantity is satisfied, or throw InsufficientStockException.
    /// </summary>
    public static IReadOnlyList<FefoAllocationItem> Allocate(
        int medicineId,
        int requestedQuantity,
        IEnumerable<FefoBatchCandidate> candidates,
        DateOnly? asOfDate = null)
    {
        if (requestedQuantity <= 0)
        {
            throw new PharmaStockException("Requested sale quantity must be greater than zero.", "INVALID_QUANTITY");
        }

        var today = asOfDate ?? DateOnly.FromDateTime(DateTime.UtcNow);

        var eligible = candidates
            .Where(b => b.MedicineId == medicineId && b.AvailableQuantity > 0 && b.ExpiryDate > today)
            .OrderBy(b => b.ExpiryDate)
            .ThenBy(b => b.BatchId)
            .ToList();

        int totalAvailable = eligible.Sum(b => b.AvailableQuantity);
        if (totalAvailable < requestedQuantity)
        {
            throw new InsufficientStockException(medicineId, requestedQuantity, totalAvailable);
        }

        var allocations = new List<FefoAllocationItem>();
        int remaining = requestedQuantity;

        foreach (var batch in eligible)
        {
            if (remaining == 0)
            {
                break;
            }

            int take = Math.Min(remaining, batch.AvailableQuantity);
            allocations.Add(new FefoAllocationItem(
                batch.BatchId,
                batch.BatchNumber,
                batch.ExpiryDate,
                take,
                batch.SellingPrice));
            remaining -= take;
        }

        return allocations;
    }
}
