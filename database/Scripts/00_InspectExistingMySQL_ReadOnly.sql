-- ============================================================================
-- PharmaStock - Read-Only MySQL 8.0 Inspection Script
-- Target: 127.0.0.1:3306 (MySQL Server 8.0.36)
-- SAFETY: Strictly READ-ONLY (SHOW / SELECT from information_schema).
--         Does NOT modify, drop, truncate, or alter any database or record.
-- ============================================================================

-- 1. List all non-system databases/schemas
SHOW DATABASES;

-- 2. Replace 'your_pharmastock_schema' with your actual schema name below
--    and run Sections 2-5 in MySQL Workbench or mysql CLI.

-- List all tables and approximate row counts in the target schema
SELECT
    TABLE_NAME,
    TABLE_TYPE,
    ENGINE,
    TABLE_ROWS,
    CREATE_TIME,
    UPDATE_TIME
FROM information_schema.TABLES
WHERE TABLE_SCHEMA = 'pharmastock'
ORDER BY TABLE_NAME;

-- List all columns, data types, nullability, and keys
SELECT
    TABLE_NAME,
    ORDINAL_POSITION,
    COLUMN_NAME,
    COLUMN_TYPE,
    IS_NULLABLE,
    COLUMN_KEY,
    COLUMN_DEFAULT,
    EXTRA
FROM information_schema.COLUMNS
WHERE TABLE_SCHEMA = 'pharmastock'
ORDER BY TABLE_NAME, ORDINAL_POSITION;

-- List all foreign key relationships
SELECT
    CONSTRAINT_NAME,
    TABLE_NAME,
    COLUMN_NAME,
    REFERENCED_TABLE_NAME,
    REFERENCED_COLUMN_NAME
FROM information_schema.KEY_COLUMN_USAGE
WHERE TABLE_SCHEMA = 'pharmastock'
  AND REFERENCED_TABLE_NAME IS NOT NULL
ORDER BY TABLE_NAME, CONSTRAINT_NAME;

-- List table constraints and indexed key columns (PK, UNIQUE, FK)
SELECT
    tc.TABLE_NAME,
    tc.CONSTRAINT_NAME,
    tc.CONSTRAINT_TYPE,
    kcu.ORDINAL_POSITION,
    kcu.COLUMN_NAME
FROM information_schema.TABLE_CONSTRAINTS tc
LEFT JOIN information_schema.KEY_COLUMN_USAGE kcu
  ON tc.TABLE_SCHEMA = kcu.TABLE_SCHEMA
 AND tc.TABLE_NAME = kcu.TABLE_NAME
 AND tc.CONSTRAINT_NAME = kcu.CONSTRAINT_NAME
WHERE tc.TABLE_SCHEMA = 'pharmastock'
ORDER BY tc.TABLE_NAME, tc.CONSTRAINT_NAME, kcu.ORDINAL_POSITION;
