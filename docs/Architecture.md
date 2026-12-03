# PharmaStock System Architecture

## 1. Overview
PharmaStock is an integrated pharmacy inventory management monorepo built on **.NET 10 LTS**, **ASP.NET Core MVC & Web API**, **EF Core Code First (Microsoft SQL Server)**, **Ocelot API Gateway**, **Redis**, **Azure Service Bus**, **Azure Functions (Timer + Durable)**, and **Agentic AI (Microsoft Foundry Agent + RAG + MCP)**.

```mermaid
flowchart TB
    User["Admin / Pharmacist / Supplier"] --> MVC["PharmaStock.MVC (Razor + Bootstrap 5 + jQuery/AJAX)"]
    AI["Foundry Agent + RAG"] --> MCP["MCP Server (get_expiring_medicines, get_low_stock_medicines)"]
    MCP --> GW["PharmaStock.ApiGateway (Ocelot + JWT)"]
    MVC --> MVCDB[("SQL Server: PharmaStockDb")]

    GW --> PS["PharmaStock.ProductService"]
    GW --> SS["PharmaStock.StockService"]
    GW --> OS["PharmaStock.OrderService"]

    PS --> PDB[("ProductDB")]
    PS <--> Redis[("Redis Cache")]
    SS --> SDB[("StockDB")]
    OS --> ODB[("OrderDB")]

    SS -- "StockBelowReorderEvent" --> SB["Azure Service Bus"]
    SB --> OS
    FN["Azure Functions (Timer Expiry + Durable PO Workflow)"] --> SB
    KV["Azure Key Vault & App Configuration"] -.-> PS & SS & OS & GW & MVC
```

## 2. Shared Core (`PharmaStock.Shared`)
To eliminate duplicate business logic between MVC and microservices, `PharmaStock.Shared` provides:
- `FefoAllocator`: Canonical First-Expiry-First-Out batch allocation engine.
- `ReorderCalculator`: Suggested reorder quantities and 7/30/60-day expiry bucket classification.
- `FutureDateAttribute` / `DateAfterAttribute`: Reusable validation attributes.
- `StockBelowReorderEvent`, `PurchaseOrderCreatedEvent`, `ExpiryAlertEvent`: Service Bus integration contracts.
- `CsvSerializer`: Generic RFC-4180 CSV import/export helper.

## 3. Microservice Boundaries (Database-per-Service)
- **ProductService (`ProductDB`):** Medicines, Categories, Suppliers, and Redis-cached medicine search.
- **StockService (`StockDB`):** Batches, StockMovements, FEFO deduction endpoint, near-expiry reporting, reorder detection, and Azure Service Bus event publishing.
- **OrderService (`OrderDB`):** Sales, Purchase Orders, and Azure Service Bus consumer generating POs on `StockBelowReorderEvent`.
- **ApiGateway:** Ocelot reverse proxy enforcing JWT bearer authentication, role-based routes, and security headers.
