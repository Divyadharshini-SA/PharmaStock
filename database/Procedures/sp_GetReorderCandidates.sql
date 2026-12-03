-- ============================================================================
-- MySQL 8.0 Function & Stored Procedure for Available Stock & Reorder Detection
-- ============================================================================
DROP FUNCTION IF EXISTS fn_GetMedicineAvailableStock;
DROP PROCEDURE IF EXISTS sp_GetReorderCandidates;

DELIMITER //

CREATE FUNCTION fn_GetMedicineAvailableStock(p_MedicineId INT)
RETURNS INT
READS SQL DATA
BEGIN
    DECLARE v_Total INT DEFAULT 0;

    SELECT COALESCE(SUM(b.AvailableQuantity), 0)
    INTO v_Total
    FROM Batches b
    WHERE b.MedicineId = p_MedicineId
      AND b.AvailableQuantity > 0
      AND b.ExpiryDate > UTC_DATE();

    RETURN v_Total;
END //

CREATE PROCEDURE sp_GetReorderCandidates()
BEGIN
    SELECT
        m.Id AS MedicineId,
        m.Name AS MedicineName,
        m.Sku,
        fn_GetMedicineAvailableStock(m.Id) AS AvailableStock,
        m.ReorderLevel,
        m.TargetStockLevel,
        CASE
            WHEN m.TargetStockLevel > m.ReorderLevel
                THEN m.TargetStockLevel - fn_GetMedicineAvailableStock(m.Id)
            ELSE (m.ReorderLevel * 2) - fn_GetMedicineAvailableStock(m.Id)
        END AS SuggestedOrderQuantity
    FROM Medicines m
    WHERE m.IsActive = 1
      AND fn_GetMedicineAvailableStock(m.Id) <= m.ReorderLevel
    ORDER BY AvailableStock ASC;
END //

DELIMITER ;
