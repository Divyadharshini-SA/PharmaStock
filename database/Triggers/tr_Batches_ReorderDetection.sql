-- ============================================================================
-- MySQL 8.0 Trigger: tr_Batches_ReorderDetection
-- Logs an audit entry whenever batch quantity updates push a medicine at/below ReorderLevel.
-- ============================================================================
DROP TRIGGER IF EXISTS tr_Batches_ReorderDetection;

DELIMITER //

CREATE TRIGGER tr_Batches_ReorderDetection
AFTER UPDATE ON Batches
FOR EACH ROW
BEGIN
    DECLARE v_Available INT DEFAULT 0;
    DECLARE v_ReorderLevel INT DEFAULT 0;
    DECLARE v_Name VARCHAR(150);
    DECLARE v_Sku VARCHAR(40);

    IF NEW.AvailableQuantity <> OLD.AvailableQuantity THEN
        SELECT Name, Sku, ReorderLevel
        INTO v_Name, v_Sku, v_ReorderLevel
        FROM Medicines
        WHERE Id = NEW.MedicineId;

        SET v_Available = fn_GetMedicineAvailableStock(NEW.MedicineId);

        IF v_Available <= v_ReorderLevel THEN
            INSERT INTO AuditLogs (UserName, Action, EntityName, EntityId, Details, TimestampUtc)
            VALUES (
                'MySQLTrigger',
                'ReorderThresholdReached',
                'Medicine',
                CAST(NEW.MedicineId AS CHAR(60)),
                CONCAT('Medicine ', v_Name, ' (SKU ', v_Sku, ') stock dropped to ',
                       v_Available, ' <= ReorderLevel ', v_ReorderLevel),
                UTC_TIMESTAMP()
            );
        END IF;
    END IF;
END //

DELIMITER ;
