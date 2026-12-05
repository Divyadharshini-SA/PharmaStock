# PharmaStock – Complete Project Documentation & Reviewer Guide

**Project Name:** PharmaStock – Pharmacy Inventory Management System with Batch & Expiry Tracking  
**Framework:** .NET 10 LTS (ASP.NET Core MVC, ASP.NET Core Web API, EF Core 10, Ocelot 25.0.3)  
**Database:** MySQL 8.0 (`MySql.EntityFrameworkCore 10.0.12`, local `127.0.0.1:3306`)  
**Testing:** xUnit + Moq (`25 / 25` passing tests)

---

## 1. High-Level Architecture

PharmaStock is structured as an integrated **monorepo** combining a full-stack **ASP.NET Core MVC** frontend with an **Ocelot API Gateway** and **3 domain microservices**, backed by **MySQL 8.0**, **Azure Serverless/Cloud definitions**, and an **AI Assistant (RAG + MCP + Foundry)**.

```mermaid
flowchart TB
    Browser["Browser (Admin / Pharmacist / Supplier)"] -->|"HTTPS :7026 / HTTP :5291 (Cookie Auth + CSRF)"| MVC["PharmaStock.MVC (Razor + Bootstrap 5 + jQuery/AJAX)"]
    MVC -->|"ASP.NET Core Identity"| AuthDB[("MySQL: pharmastock")]
    MVC -->|"Typed HttpClient + GatewayBearerTokenHandler (JWT)"| GW["PharmaStock.ApiGateway (Ocelot :5100)"]

    Postman["Postman / MCP Server"] -->|"JWT Bearer Token"| GW

    GW -->|"/gateway/auth/* & /gateway/products/*"| PS["PharmaStock.ProductService (:5101)"]
    GW -->|"/gateway/stock/*"| SS["PharmaStock.StockService (:5102)"]
    GW -->|"/gateway/orders/*"| OS["PharmaStock.OrderService (:5103)"]

    PS --> PDB[("MySQL: pharmastock_product")]
    PS <-->|"IDistributedCache"| Redis[("Redis / Memory Cache")]
    SS --> SDB[("MySQL: pharmastock_stock")]
    OS --> ODB[("MySQL: pharmastock_order")]

    SS -.->|"StockBelowReorderEvent (Azure Service Bus)"| OS
    FN["PharmaStock.Functions (Timer + Durable PO)"] -.-> SS
    AI["ai-agent (RAG + MCP + Foundry)"] -.-> GW
```

---

## 2. Complete Folder & File Explanation

### Root Files (`d:\PharmaStock\`)
| File | Purpose |
| :--- | :--- |
| `PharmaStock.slnx` | .NET 10 solution linking all 8 projects (`Shared`, `MVC`, `ProductService`, `StockService`, `OrderService`, `ApiGateway`, `Functions`, `Tests`). |
| `README.md` | Project overview, setup instructions, User Secrets commands, and run guide. |
| `PHARMASTOCK_REQUIREMENT_AUDIT.md` | Requirement-by-requirement audit report across M1–M4. |
| `dotnet-tools.json` | Local .NET CLI tool manifest containing `dotnet-ef` (`10.0.0`). |
| `.gitignore` | Standard .NET / IDE ignore rules ensuring `bin/`, `obj/`, and secrets are not committed. |
| `.github/workflows/ci-cd.yml` | GitHub Actions pipeline (`restore → build → test → Docker build → ACR push → Dev deploy → Prod approval → Prod deploy`). |
| `.vscode/settings.json`, `tasks.json` | Local editor settings (maps `database/**/*.sql` away from T-SQL MSSQL parser warnings). |

---

### `src/` – Application & Microservice Projects

#### A. `src/PharmaStock.Shared/` (Shared Domain Core & Security)
Contains canonical business logic, contracts, validation, and security helpers shared by MVC and all microservices so logic is never duplicated:
- **`BusinessLogic/FefoAllocator.cs`**: Pure First-Expiry-First-Out algorithm. Filters out expired/empty batches, sorts by earliest `ExpiryDate` then `BatchId`, splits sales across multiple batches, and throws `InsufficientStockException` if total valid stock is too low.
- **`BusinessLogic/ReorderCalculator.cs`**: Computes `SuggestedReorderQuantity` (`TargetStockLevel - AvailableStock`) and classifies batches into `ExpiryBucket` (`Expired`, `Within7Days`, `Within30Days`, `Within60Days`, `Healthy`).
- **`Constants/PharmaConstants.cs`**: Canonical `Roles` (`Admin`, `Pharmacist`, `Supplier`), `SupplierIdClaim` (`"supplier_id"`), `Policies`, `CacheKeys`, and `FeatureFlags` (`SupplierAutoOrdering`).
- **`DTOs/InventoryDtos.cs` & `DTOs/ApiGatewayDtos.cs`**: Strongly typed request/response records used between MVC, Ocelot Gateway, and the 3 microservices (`MedicineDto`, `BatchDto`, `FefoDeductApiRequest`, `PurchaseOrderRecordDto`, `TokenLoginRequest`, etc.).
- **`Enums/DomainEnums.cs`**: `StockMovementType`, `PurchaseOrderStatus`, `ExpiryBucket`, `SaleStatus`.
- **`Events/IntegrationEvents.cs`**: Event contracts (`StockBelowReorderEvent`, `PurchaseOrderCreatedEvent`, `ExpiryAlertEvent`).
- **`Exceptions/PharmaStockExceptions.cs`**: Domain exception hierarchy (`PharmaStockException`, `InsufficientStockException`, `DuplicateBatchException`, `InvalidExpiryException`, `DuplicateActivePurchaseOrderException`).
- **`Security/JwtSettingsHelper.cs`**: Central JWT signing-key validator (`ResolveValidSigningKey` fails fast if missing or `< 32` chars), `BuildTokenValidationParameters`, and `CreateJwtToken` (embeds email, roles, and `supplier_id` claim).
- **`Utilities/ConnectionStringHelper.cs`**: Builds MySQL connection strings from `appsettings.json` + `.NET User Secrets` / environment variables (`PHARMASTOCK_MYSQL_USER`, `PHARMASTOCK_MYSQL_PASSWORD`).
- **`Utilities/CsvSerializer.cs`**: Generic RFC-4180 CSV exporter (`Export<T>`) and header-aware CSV parser (`ParseWithHeaders`).
- **`Validation/FutureDateAttribute.cs` & `DateAfterAttribute.cs`**: Custom `ValidationAttribute` classes enforcing future expiry dates and `ExpiryDate > ManufacturingDate`.

#### B. `src/PharmaStock.MVC/` (Frontend & Identity Host — Port `7026` HTTPS / `5291` HTTP)
- **`Program.cs`**: Configures `JwtSettingsHelper` validation, `PharmaStockDbContext` (MySQL `pharmastock`), ASP.NET Core Identity (`ApplicationUser`, `IdentityRole`, `PharmaUserClaimsPrincipalFactory`), Session, Authorization policies, `GatewayBearerTokenHandler` + typed `HttpClient<IPharmaGatewayClient, PharmaGatewayClient>`, `AuditActionFilter`, `GlobalExceptionMiddleware`, security headers (`X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy`, `Content-Security-Policy`), and startup `DbSeeder.TrySeedAsync`.
- **`Data/PharmaStockDbContext.cs` & `DbSeeder.cs` & `Migrations/`**: Identity + domain EF Core model with `DateOnly` MySQL value converters and `InitialCreate` migration (`20261202171318_InitialCreate.cs`).
- **`Services/Gateway/GatewayBearerTokenHandler.cs`**: `DelegatingHandler` that reads the logged-in MVC user's `ClaimsPrincipal` (`Email`, `Roles`, `supplier_id`), mints a short-lived signed JWT, and attaches `Authorization: Bearer <token>` on every Gateway call.
- **`Services/Gateway/PharmaGatewayClient.cs`**: Typed `HttpClient` implementing `IPharmaGatewayClient`, calling `/gateway/products/*`, `/gateway/stock/*`, and `/gateway/orders/*` on Ocelot (`http://localhost:5100`).
- **`Services/PharmaUserClaimsPrincipalFactory.cs`**: Adds `supplier_id` claim from `ApplicationUser.SupplierId` to Identity cookies on login.
- **`Controllers/`**:
  - `AccountController.cs`: Login (`lockoutOnFailure: true`), Register (blocks `Admin` self-registration; allows `Pharmacist` / `Supplier`), Logout, AccessDenied, and Admin-only User Management (`/users`, `/users/create`).
  - `HomeController.cs`: Role-aware Dashboard (`/`), Preferences/Settings (`/preferences`, cookies & session), Error handler.
  - `MedicinesController.cs`: List, live AJAX search (`/medicines/search-ajax`), Details, Create, Edit, Admin-only Delete, `[Remote]` SKU check (`/medicines/check-sku`), CSV Export & Import.
  - `CategoriesController.cs` & `SuppliersController.cs`: Manage categories and suppliers via ProductService (`SuppliersController.Create` is `Admin`-only).
  - `BatchesController.cs`: List/filter batches, Add Batch, `[Remote]` duplicate batch check (`/batches/check-batch-number`), AJAX availability check (`/batches/check-availability`).
  - `StockController.cs`: Stock movement ledger and live AJAX filtering (`/stock/filter-ajax`).
  - `SalesController.cs`: FEFO dispensing POS (`/sales`) calling `/gateway/stock/fefo-deduct` + `/gateway/orders/sales`, plus automatic reorder PO creation.
  - `PurchaseOrdersController.cs`: Lists POs (Supplier users see only their own POs), Create PO, Approve PO (`Admin`-only), Receive Stock (marks PO received + adds batch via StockService).
  - `ReportsController.cs`: Expiry Reports (`/reports/expiry/{days:int:range(0,365)?}` and `/expiry-window/{days:int:range(0,365)}` supporting `0`, `7`, `30`, `60` days) and Stock Reports (`/reports/stock`).
  - `AiAssistantController.cs`: Grounded expiry & reorder analysis citing RAG documents, with modal user confirmation (`ConfirmReorder`) before PO creation.
- **`Filters/AuditActionFilter.cs`**: Global `IAsyncActionFilter` logging controller actions, user identity, and latency.
- **`Middleware/GlobalExceptionMiddleware.cs`**: Catches domain/unhandled exceptions and returns JSON for AJAX or redirects to `/Home/Error`.
- **`TagHelpers/StockBadgeTagHelper.cs`**: Custom `<stock-badge>` and `<expiry-badge>` Razor Tag Helpers.
- **`Models/Entities/`, `Models/ViewModels/`, `Repositories/`, `Services/`**: Core domain models (`IValidatableObject` on `Batch` & `BatchFormViewModel`), generic `IRepository<T>`/`Repository<T>`, `IUnitOfWork`, and service layer tested by xUnit/Moq.
- **`Views/` & `wwwroot/`**: Bootstrap 5 responsive sidebar dashboard, partial views (`_SummaryCards`, `_NearExpiryTable`, `_ToastPartial`, `_ConfirmModal`, `_ValidationScriptsPartial`), jQuery AJAX scripts, and client-side table pagination (`site.js`).

#### C. `src/PharmaStock.ApiGateway/` (Ocelot API Gateway — Port `5100`)
- **`Program.cs`**: Enforces `JwtSettingsHelper.BuildTokenValidationParameters`, sets strict security headers, and runs `app.UseOcelot()`.
- **`ocelot.json`**: Routes:
  - `POST /gateway/auth/{everything}` → `ProductService` (`5101`)
  - `GET/POST/PUT/DELETE /gateway/products/medicines...`, `/gateway/products/categories`, `/gateway/products/suppliers` (JWT required) → `ProductService` (`5101`)
  - `GET/POST /gateway/stock/{everything}` (JWT required) → `StockService` (`5102`)
  - `GET/POST /gateway/orders/{everything}` (JWT required) → `OrderService` (`5103`)

#### D. `src/PharmaStock.ProductService/` (Port `5101`, DB: `pharmastock_product`)
- **`Controllers/AuthController.cs`**: `POST /api/auth/token` verifies email + hashed password against `AspNetUsers` (`pharmastock`), checks `LockoutEnd`, reads `AspNetRoles` and `SupplierId`, and issues a signed JWT (`401` on bad credentials).
- **`Controllers/MedicinesController.cs`**: `MedicinesController` (`GET`, `GET {id}`, `check-sku`, `POST`, `PUT`, `DELETE`, Redis/`IDistributedCache` caching + invalidation), `CategoriesController`, `SuppliersController`.
- **`Data/ProductDbContext.cs`**: `ProductDbContext` + `ProductDbInitializer` (auto-creates `pharmastock_product` and seeds 6 categories, 4 suppliers, 9 medicines).

#### E. `src/PharmaStock.StockService/` (Port `5102`, DB: `pharmastock_stock`)
- **`Controllers/StockController.cs`**: Manages batches, duplicate-batch & future-expiry enforcement, `GET movements`, `POST fefo-deduct` (using `FefoAllocator`), `GET expiring?days=`, `GET low-stock`, `GET summary`, `POST catalog-sync`.
- **`Services/ServiceBusEventPublisher.cs`**: Publishes `StockBelowReorderEvent` to Azure Service Bus queue `stock-below-reorder` when configured (logs cleanly if offline).
- **`Data/StockDbContext.cs`**: `StockDbContext` (with `DateOnly` converter) + `StockDbInitializer` (auto-creates `pharmastock_stock` and seeds 9 catalog items, 11 batches across all expiry buckets, and receipt movements).

#### F. `src/PharmaStock.OrderService/` (Port `5103`, DB: `pharmastock_order`)
- **`Controllers/OrdersController.cs`**: `GET/POST sales`, `GET/POST purchase-orders` (duplicate active PO prevention + strict `Supplier` isolation by `supplier_id` claim), `POST approve` (`Admin` only), `POST receive`, `GET summary` (hides sales totals from `Supplier`).
- **`Workers/ServiceBusReorderConsumer.cs`**: Background worker subscribing to `stock-below-reorder` queue in Azure Service Bus.
- **`Data/OrderDbContext.cs`**: `OrderDbContext` + `OrderDbInitializer` (auto-creates `pharmastock_order` and seeds 2 sample sales and 2 purchase orders).

---

### `functions/` – Serverless Azure Functions
- **`functions/PharmaStock.Functions/`**:
  - `ExpiryNotificationFunction.cs`: Daily `TimerTrigger("0 0 6 * * *")` checking near-expiry batches.
  - `PurchaseOrderWorkflowFunction.cs`: Durable Function (`PurchaseOrderOrchestration`) orchestrating `ValidateReorderStep` → external `ManagerApproval` event (72h timeout) → `DispatchPurchaseOrderStep` → `NotifySupplierStep`.

---

### `tests/` – Automated Test Suite (`tests/PharmaStock.Tests/`)
- **`SharedDomainTests.cs`** (7 tests): FEFO earliest-batch allocation, insufficient-stock rejection, reorder calculation & expiry buckets, custom date validation attributes, CSV round-trip, JWT weak/missing key rejection, JWT `supplier_id` claim validation.
- **`MvcServiceTests.cs`** (12 tests): Moq-based tests for `MedicineService`, `BatchService`, `SaleService`, `ReorderService`, and `ReportService` covering success and failure paths.
- **`SecurityAndGatewayTests.cs`** (6 tests): `OrdersController` Supplier PO isolation, missing `supplier_id` forbid check, Supplier sales revenue hiding, `GatewayBearerTokenHandler` auth header injection/omission, `AccountController.Register` blocking `Admin` self-registration, and `PharmaGatewayClient` Gateway URL routing.

---

### `ai-agent/` – Agentic AI, RAG & MCP Server
- **`RAG/documents/`**: 5 SOP markdown files (`01_ExpiryManagementGuidelines.md` through `05_InventoryFAQs.md`).
- **`RAG/rag_retriever.py`**: TF-IDF cosine-similarity vector retriever over `documents/` (with optional Azure AI Search REST integration).
- **`MCPServer/server.py`**: Stdio JSON-RPC 2.0 MCP server exposing `get_expiring_medicines` and `get_low_stock_medicines` with `Admin`/`Pharmacist` RBAC checks calling Ocelot Gateway REST endpoints.
- **`FoundryAgent/agent.py`**: Microsoft Foundry Agent orchestration combining RAG + MCP tools to answer *"Which medicines expire this month and what should we reorder?"* with Responsible AI confirmation guardrails.

---

### `database/` & `infrastructure/` & `docs/`
- **`database/`**: `Scripts/00_InspectExistingMySQL_ReadOnly.sql`, `Scripts/01_Indexes_And_MigrationPlan.sql`, `Views/vw_NearExpiryMedicines.sql`, `Procedures/sp_GetReorderCandidates.sql`, `Triggers/tr_Batches_ReorderDetection.sql`.
- **`infrastructure/docker/`**: Multi-stage `Dockerfile.*` for `mvc`, `productservice`, `stockservice`, `orderservice`, `apigateway` + `docker-compose.yml`.
- **`infrastructure/azure/main.bicep`**: Azure IaC template (ACR, Key Vault, App Configuration with `SupplierAutoOrdering` feature flag, Service Bus, Redis, AI Search, App Service Plan & Web App).
- **`infrastructure/postman/PharmaStock.postman_collection.json`**: Ready-to-import Postman collection targeting `http://localhost:5100/gateway/...`.
- **`docs/`**: `Architecture.md`, `DatabaseDesign.md`, `API.md`, `ResponsibleAI.md`, and this `PROJECT_REVIEW_GUIDE.md`.

---

## 3. Core End-to-End Workflows (How Everything Works Together)

### Workflow 1: Login & Secure MVC-to-Gateway Communication
1. User submits `/Account/Login` → `AccountController` verifies password via ASP.NET Core Identity (`pharmastock`, `lockoutOnFailure: true`).
2. `PharmaUserClaimsPrincipalFactory` adds `supplier_id` to the user's `ClaimsPrincipal` if linked to a supplier.
3. On any MVC page action (e.g., `/medicines`), the controller calls `IPharmaGatewayClient`.
4. `GatewayBearerTokenHandler` reads the authenticated `HttpContext.User`, mints a short-lived HMAC-SHA256 JWT via `JwtSettingsHelper`, and adds `Authorization: Bearer <token>`.
5. Ocelot API Gateway (`:5100`) validates the JWT signature, issuer, audience, and expiry, then forwards the request to the target microservice (`:5101`, `:5102`, or `:5103`), which enforces `[Authorize(Roles = ...)]`.

### Workflow 2: Medicine Management & Caching
1. Navigating to `/medicines` triggers `MedicinesController.Index`, which fetches medicines from `ProductService` (`/gateway/products/medicines`, cached in `IDistributedCache`) and batches from `StockService` (`/gateway/stock/batches`) in parallel.
2. Live typing in the search box runs jQuery AJAX (`GET /medicines/search-ajax`) without refreshing the page.
3. Creating or editing a medicine runs `[Remote]` SKU uniqueness validation (`/medicines/check-sku`), saves to `ProductService` (`pharmastock_product`), invalidates the medicine cache, and syncs reorder metadata to `StockService` (`/gateway/stock/catalog-sync`).

### Workflow 3: Batch Entry & Expiry Reports
1. Adding a batch at `/batches/create` validates `[FutureDate]`, `[DateAfter]`, `IValidatableObject` (`SellingPrice >= PurchasePrice`), and `[Remote]` batch uniqueness per medicine.
2. `StockService` (`POST /api/stock/batches`) persists the `BatchEntity` and logs a `PurchaseReceipt` row in `StockMovements`.
3. `/reports/expiry` supports 4 attribute-routed windows (`0` = Already Expired, `7` = Within 7 Days + Expired, `30` = Within 30 Days, `60` = Within 60 Days).

### Workflow 4: FEFO Sale & Automatic Low-Stock Reorder
1. On `/sales`, selecting a medicine immediately runs an AJAX availability check (`GET /batches/check-availability`) showing total non-expired stock.
2. Submitting a sale calls `StockService` (`POST /api/stock/fefo-deduct`) via Ocelot:
   - `FefoAllocator.Allocate` excludes expired (`ExpiryDate <= today`) and empty batches, sorts earliest `ExpiryDate` first, and deducts across batches inside a database transaction (`StockDB`).
   - Negative `SaleFefo` `StockMovements` are recorded.
   - If remaining stock `<= ReorderLevel`, `TriggeredLowStockAlert = true` is returned (and `StockBelowReorderEvent` is published if Azure Service Bus is configured).
3. `SalesController` then calls `OrderService` (`POST /gateway/orders/sales`) to record the `Sale` & `SaleItems`, and if low stock was triggered, creates a `PendingApproval` Purchase Order (`POST /gateway/orders/purchase-orders`) while preventing duplicate active POs.

### Workflow 5: Purchase Order Approval, Receiving & Supplier Isolation
1. **Supplier** users log in → `_Layout.cshtml` shows only Dashboard, Purchase Orders, and Settings. `OrderService` reads their `supplier_id` JWT claim and filters `PurchaseOrders` strictly to `po.SupplierId == supplierId` (sales totals and internal pricing remain hidden).
2. **Admin** approves a pending PO (`POST /purchase-orders/approve/{id}` → `OrderService`).
3. **Admin/Pharmacist** clicks **Receive Stock** (`POST /purchase-orders/receive/{id}`): marks the PO `Received` in `OrderService` and automatically creates a new `RCV-...` batch in `StockService`.

---

## 4. Quick Reviewer Demonstration Checklist

### Start All 5 Processes (in 5 PowerShell terminals inside `d:\PharmaStock`)
```powershell
# 1. Product Service
dotnet run --project src/PharmaStock.ProductService --urls http://localhost:5101

# 2. Stock Service
dotnet run --project src/PharmaStock.StockService --urls http://localhost:5102

# 3. Order Service
dotnet run --project src/PharmaStock.OrderService --urls http://localhost:5103

# 4. Ocelot API Gateway
dotnet run --project src/PharmaStock.ApiGateway --urls http://localhost:5100

# 5. MVC Web Frontend
dotnet run --project src/PharmaStock.MVC --launch-profile https
```
Open **https://localhost:7026** (or **http://localhost:5291**).

### Key Talking Points for Reviewer Q&A
- **Why Ocelot + 3 Microservices?** Clean database-per-service isolation (`pharmastock_product`, `pharmastock_stock`, `pharmastock_order`), single entry point at `:5100`, JWT validation at both Gateway and downstream services.
- **How is duplicate business logic avoided?** `FefoAllocator`, `ReorderCalculator`, `JwtSettingsHelper`, `CsvSerializer`, and DTOs live once in `PharmaStock.Shared` and are reused by MVC, services, and unit tests.
- **How are secrets protected?** Zero passwords or JWT keys are committed; all credentials live in `.NET User Secrets` / environment variables via `ConnectionStringHelper` and `JwtSettingsHelper`.
- **How is AI safety enforced?** The AI Assistant only reads non-sensitive operational stock/expiry data, grounds answers in `ai-agent/RAG/documents/*.md`, restricts access to `Admin`/`Pharmacist`, and always requires human modal confirmation before creating a Purchase Order.
