-- ============================================================================
-- PharmaStock MySQL 8.0 Search Indexes & Setup Notes
-- Target: 127.0.0.1:3306, schema: pharmastock
-- ============================================================================

-- Non-destructive schema creation if not already created:
CREATE DATABASE IF NOT EXISTS pharmastock CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;
USE pharmastock;

-- Composite search index (run after EF Core migrations create the Medicines table)
CREATE INDEX IX_Medicines_Search_Cover
    ON Medicines (Name, GenericName, Sku);
