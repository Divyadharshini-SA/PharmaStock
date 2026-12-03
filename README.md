# PharmaStock – Complete Pharmacy Inventory Management System

PharmaStock is a full-stack, cloud-ready pharmacy inventory management monorepo built on **.NET 10 LTS**, **ASP.NET Core MVC & Web API**, **EF Core Code First (Microsoft SQL Server)**, **Ocelot API Gateway**, **Redis**, **Azure Service Bus**, **Azure Functions (Timer + Durable)**, and **Agentic AI (Microsoft Foundry Agent + RAG + MCP)**.

---

## 1. Architecture Diagram

```mermaid
flowchart LR
    UI["PharmaStock.MVC (Razor + Bootstrap 5 + jQuery/AJAX)"] --> MVCDB[("SQL Server: PharmaStockDb")]
    AI["Foundry Agent + RAG"] --> MCP["MCP Server (Python)"]
    MCP --> GW["PharmaStock.ApiGateway (Ocelot + JWT)"]
    GW --> PS["ProductService (ProductDB + Redis)"]
    GW --> SS["StockService (StockDB)"]
    GW --> OS["OrderService (OrderDB)"]
    SS -- "StockBelowReorderEvent" --> SB["Azure Service Bus"]
    SB --> OS
    FN["Azure Functions (Expiry Timer + Durable PO)"] --> SB
    KV["Azure Key Vault & App Configuration"] -.-> UI & PS & SS & OS & GW
```

---

## 2. Repository Structure

- `src/PharmaStock.Shared/` — Canonical `FefoAllocator`, `ReorderCalculator`, custom validation attributes, DTOs, integration events, exceptions, CSV serializer.
- `src/PharmaStock.MVC/` — Full-stack ASP.NET Core 10 MVC + Identity (`Admin`, `Pharmacist`, `Supplier`) + EF Core Code First + Bootstrap 5 Dashboard + AJAX + CSV import/export.
- `src/PharmaStock.ProductService/` — Microservice (`ProductDB`) + Redis caching + JWT token issuer (dev).
- `src/PharmaStock.StockService/` — Microservice (`StockDB`) + FEFO batch deduction + near-expiry/low-stock APIs + Service Bus publisher.
- `src/PharmaStock.OrderService/` — Microservice (`OrderDB`) + Sales & Purchase Orders + Service Bus consumer.
- `src/PharmaStock.ApiGateway/` — Ocelot API Gateway with JWT validation & security headers.
- `functions/PharmaStock.Functions/` — .NET 10 Isolated Timer Function (`ExpiryNotificationTimer`) & Durable Function (`PurchaseOrderOrchestration`).
- `tests/PharmaStock.Tests/` — xUnit + Moq service-layer & FEFO test suite.
- `ai-agent/` — RAG documents & vector retriever (`RAG/`), REST-backed MCP server (`MCPServer/`), Microsoft Foundry Agent (`FoundryAgent/`).
- `database/` — Read-only MySQL inspection script, MySQL-to-SQL Server migration notes, SQL View (`vw_NearExpiryMedicines`), Stored Procedure/Function (`sp_GetReorderCandidates`, `fn_GetMedicineAvailableStock`), Trigger (`tr_Batches_ReorderDetection`).
- `infrastructure/` — Dockerfiles, `docker-compose.yml`, Azure Bicep (`main.bicep`), Postman collection.
- `docs/` — [Architecture.md](docs/Architecture.md), [DatabaseDesign.md](docs/DatabaseDesign.md), [API.md](docs/API.md), [ResponsibleAI.md](docs/ResponsibleAI.md).

---

## 3. Local Development Setup (Optimized for 8 GB RAM / Windows 11)

### Prerequisites
1. **.NET 10 SDK** (`10.0.404` or later).
2. **MySQL Server 8.0.36** running at `127.0.0.1:3306` with schema `pharmastock` (`CREATE DATABASE IF NOT EXISTS pharmastock;`).
3. **Python 3.10+** (for `ai-agent/` RAG & MCP scripts).

### Step 1: Restore, Build & Run Tests
```powershell
dotnet restore PharmaStock.slnx
dotnet test
```

### Step 2: Configure Local User Secrets (No Hardcoded Passwords)
```powershell
# MySQL credentials (stored locally in User Secrets, never committed):
dotnet user-secrets --project src/PharmaStock.MVC set "MySql:User" "root"
dotnet user-secrets --project src/PharmaStock.MVC set "MySql:Password" "<YourMySqlPassword>"

# Optional seed Admin password for MVC local dev:
dotnet user-secrets --project src/PharmaStock.MVC set "SeedUsers:AdminPassword" "<YourStrongLocalPassword>"

# Required JWT signing key (>= 32 chars) if running Microservices + Gateway:
$env:PHARMASTOCK_JWT_KEY="ReplaceWithASecure32PlusCharacterDevKey!"
```

### Step 3: Apply EF Core MySQL Migrations
```powershell
dotnet tool restore
dotnet dotnet-ef database update --project src/PharmaStock.MVC
```
Then apply the MySQL View, Function/Procedure, and Trigger from `database/Views/`, `database/Procedures/`, and `database/Triggers/` against `pharmastock`.

### Step 4: Run Frontend + MVC Backend
```powershell
dotnet run --project src/PharmaStock.MVC --launch-profile https
```
Open **https://localhost:7026** (or **http://localhost:5291**). Sample categories, suppliers, medicines, and batches seed automatically when MySQL connects.

### Step 5: Run Microservices & Ocelot Gateway (Optional / Selective)
```powershell
dotnet run --project src/PharmaStock.ProductService --urls http://localhost:5101
dotnet run --project src/PharmaStock.StockService --urls http://localhost:5102
dotnet run --project src/PharmaStock.OrderService --urls http://localhost:5103
dotnet run --project src/PharmaStock.ApiGateway --urls http://localhost:5100
```
Import [PharmaStock.postman_collection.json](infrastructure/postman/PharmaStock.postman_collection.json) into Postman to test gateway routes.

---

## 4. AI Assistant, RAG & MCP Usage
- **MVC Built-in Assistant:** Navigate to `/ai-assistant` after signing in as `Admin` or `Pharmacist`.
- **Standalone RAG Test:**
  ```powershell
  python ai-agent/RAG/rag_retriever.py
  ```
- **MCP Server (stdio):**
  ```powershell
  $env:PHARMASTOCK_USER_ROLE="Pharmacist"
  $env:PHARMASTOCK_API_TOKEN="<jwt-from-gateway-auth-token>"
  python ai-agent/MCPServer/server.py
  ```
- **Foundry Agent:**
  ```powershell
  python ai-agent/FoundryAgent/agent.py
  ```

---

## 5. Azure Cloud Deployment & CI/CD
- Provision infrastructure via [main.bicep](infrastructure/azure/main.bicep) (ACR, Key Vault, App Configuration with `SupplierAutoOrdering`, Service Bus, Redis, SQL Server, AI Search, App Service with Managed Identity).
- CI/CD pipeline in [.github/workflows/ci-cd.yml](.github/workflows/ci-cd.yml) runs `restore -> build -> test -> Docker build -> ACR push -> Development deploy -> Manual Approval -> Production deploy`.
