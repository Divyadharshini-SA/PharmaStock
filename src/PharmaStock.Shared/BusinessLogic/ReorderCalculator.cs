using PharmaStock.Shared.Enums;

namespace PharmaStock.Shared.BusinessLogic;

/// <summary>
/// Shared reorder and near-expiry bucket calculations.
/// </summary>
public static class ReorderCalculator
{
    /// <summary>
    /// Computes suggested order quantity when available stock falls at or below reorder level.
    /// Targets <paramref name="targetStockLevel"/> (or 2x reorderLevel when target is not higher).
    /// </summary>
    public static int CalculateSuggestedQuantity(int availableStock, int reorderLevel, int targetStockLevel)
    {
        if (availableStock > reorderLevel)
        {
            return 0;
        }

        int effectiveTarget = targetStockLevel > reorderLevel
            ? targetStockLevel
            : Math.Max(reorderLevel * 2, 10);

        return Math.Max(0, effectiveTarget - Math.Max(0, availableStock));
    }

    /// <summary>
    /// Classifies a batch expiry date into reporting buckets.
    /// </summary>
    public static ExpiryBucket ClassifyExpiry(DateOnly expiryDate, DateOnly? asOfDate = null)
    {
        var today = asOfDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        int days = expiryDate.DayNumber - today.DayNumber;

        return days switch
        {
            <= 0 => ExpiryBucket.Expired,
            <= 7 => ExpiryBucket.Within7Days,
            <= 30 => ExpiryBucket.Within30Days,
            <= 60 => ExpiryBucket.Within60Days,
            _ => ExpiryBucket.Healthy
        };
    }
}
