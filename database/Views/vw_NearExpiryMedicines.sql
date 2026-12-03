-- ============================================================================
-- MySQL 8.0 View: vw_NearExpiryMedicines
-- Returns batches expiring within 60 days (or already expired) with AvailableQuantity > 0.
-- ============================================================================
CREATE OR REPLACE VIEW vw_NearExpiryMedicines AS
SELECT
    b.Id AS BatchId,
    m.Id AS MedicineId,
    m.Name AS MedicineName,
    m.Sku,
    b.BatchNumber,
    b.ExpiryDate,
    b.AvailableQuantity,
    s.Name AS SupplierName,
    DATEDIFF(b.ExpiryDate, UTC_DATE()) AS DaysUntilExpiry,
    CASE
        WHEN b.ExpiryDate <= UTC_DATE() THEN 'Expired'
        WHEN DATEDIFF(b.ExpiryDate, UTC_DATE()) <= 7 THEN 'Within7Days'
        WHEN DATEDIFF(b.ExpiryDate, UTC_DATE()) <= 30 THEN 'Within30Days'
        ELSE 'Within60Days'
    END AS ExpiryBucket
FROM Batches b
INNER JOIN Medicines m ON m.Id = b.MedicineId
INNER JOIN Suppliers s ON s.Id = b.SupplierId
WHERE b.AvailableQuantity > 0
  AND b.ExpiryDate <= DATE_ADD(UTC_DATE(), INTERVAL 60 DAY);
