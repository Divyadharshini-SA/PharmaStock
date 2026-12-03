# PharmaStock Database Design (MySQL 8.0)

## 1. Entity-Relationship Overview

```mermaid
erDiagram
    Category ||--o{ Medicine : has
    Medicine ||--o{ Batch : stocked_in
    Medicine ||--o{ StockMovement : ledger
    Medicine ||--o{ MedicineSupplier : linked
    Supplier ||--o{ MedicineSupplier : supplies
    Supplier ||--o{ PurchaseOrder : receives
    PurchaseOrder ||--o{ PurchaseOrderItem : lines
    Medicine ||--o{ PurchaseOrderItem : ordered
    Sale ||--o{ SaleItem : lines
    Medicine ||--o{ SaleItem : sold
    Batch ||--o{ SaleItem : fefo_allocated
```

## 2. Database Ownership
- **PharmaStock.MVC (`pharmastock`):** Integrated EF Core Code First + Identity schema (`AspNetUsers`, `AspNetRoles`, `Categories`, `Medicines`, `Suppliers`, `MedicineSuppliers`, `Batches`, `StockMovements`, `Sales`, `SaleItems`, `PurchaseOrders`, `PurchaseOrderItems`, `AuditLogs`).
- **ProductService (`pharmastock_product`):** `Categories`, `Medicines`, `Suppliers`.
- **StockService (`pharmastock_stock`):** `Batches`, `StockMovements`, `MedicineStockConfigs`.
- **OrderService (`pharmastock_order`):** `Sales`, `SaleItems`, `PurchaseOrders`, `PurchaseOrderItems`.

## 3. SQL Objects (`database/`)
- **View:** [vw_NearExpiryMedicines.sql](file:///d:/PharmaStock/database/Views/vw_NearExpiryMedicines.sql)
- **Stored Procedure & Function:** [sp_GetReorderCandidates.sql](file:///d:/PharmaStock/database/Procedures/sp_GetReorderCandidates.sql) (`dbo.fn_GetMedicineAvailableStock`, `dbo.sp_GetReorderCandidates`)
- **Trigger:** [tr_Batches_ReorderDetection.sql](file:///d:/PharmaStock/database/Triggers/tr_Batches_ReorderDetection.sql)
- **Indexes & MySQL Migration Plan:** [01_Indexes_And_MigrationPlan.sql](file:///d:/PharmaStock/database/Scripts/01_Indexes_And_MigrationPlan.sql), [00_InspectExistingMySQL_ReadOnly.sql](file:///d:/PharmaStock/database/Scripts/00_InspectExistingMySQL_ReadOnly.sql)
