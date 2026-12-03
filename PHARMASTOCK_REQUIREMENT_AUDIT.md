# PharmaStock – Complete Project Requirement Audit

**Audit Date:** 2026-12-03  
**Scope:** Read-only architectural, code, database, build/test, DevOps, and AI compliance audit of `d:\PharmaStock` across **M1, M2, M3, and M4**.  
**Rule Adherence:** Zero existing source, config, or database files were modified during this audit. No secrets or passwords are exposed.

---

## Executive Summary & Completion Percentages

Completion is calculated strictly from **fully verified (`PASS`)** requirements (`PASS / Total`), without counting `PARTIAL` or `NOT VERIFIED` items as complete.

| Milestone | Total Items | PASS | PARTIAL | FAIL | NOT VERIFIED | Strict Verified % |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: |
| **M1 – ASP.NET Core MVC** | 36 | 31 | 4 | 1 | 0 | **86.1%** |
| **M2 – Microservices and Cloud** | 19 | 6 | 10 | 3 | 0 | **31.6%** |
| **M3 – Automated Deployment** | 20 | 4 | 12 | 4 | 0 | **20.0%** |
| **M4 – GitHub Copilot and Agentic AI** | 14 | 5 | 4 | 2 | 3 | **35.7%** |
| **Overall Project** | **89** | **46** | **30** | **10** | **3** | **51.7%** |

---

## M1 – ASP.NET Core MVC Audit

| ID | Requirement | Status | Evidence | File Path | Missing Work |
|---|---|---|---|---|---|
| M1-01 | ASP.NET Core MVC with Razor Views | PASS | 11 MVC controllers (`HomeController`, `MedicinesController`, `BatchesController`, `SalesController`, `PurchaseOrdersController`, `ReportsController`, `StockController`, `CategoriesController`, `SuppliersController`, `AccountController`, `AiAssistantController`) paired with Razor `.cshtml` views; builds with 0 errors. | `src/PharmaStock.MVC/Controllers/`, `src/PharmaStock.MVC/Views/` | None. |
| M1-02 | Layouts, Partial Views and Tag Helpers | PASS | Shared layout `_Layout.cshtml` with sidebar/topbar; 5 partial views (`_SummaryCards.cshtml`, `_NearExpiryTable.cshtml`, `_ToastPartial.cshtml`, `_ConfirmModal.cshtml`, `_ValidationScriptsPartial.cshtml`); custom `StockBadgeTagHelper` (`<stock-badge>`) and `ExpiryBadgeTagHelper` (`<expiry-badge>`) registered in `_ViewImports.cshtml`. | `src/PharmaStock.MVC/Views/Shared/_Layout.cshtml`, `src/PharmaStock.MVC/TagHelpers/StockBadgeTagHelper.cs`, `src/PharmaStock.MVC/Views/_ViewImports.cshtml` | None. |
| M1-03 | At least 5 entities | PASS | 12 entity classes defined (`ApplicationUser`, `Category`, `Medicine`, `Supplier`, `MedicineSupplier`, `Batch`, `StockMovement`, `Sale`, `SaleItem`, `PurchaseOrder`, `PurchaseOrderItem`, `AuditLog`). | `src/PharmaStock.MVC/Models/Entities/` | None. |
| M1-04 | One-to-many relationship | PASS | Configured in `PharmaStockDbContext.OnModelCreating`: `Category -> Medicine`, `Medicine -> Batch`, `Medicine -> StockMovement`, `Supplier -> PurchaseOrder`, `Sale -> SaleItem`, `PurchaseOrder -> PurchaseOrderItem`, `Batch -> SaleItem`. | `src/PharmaStock.MVC/Data/PharmaStockDbContext.cs` | None. |
| M1-05 | Many-to-many relationship | PASS | Explicit join entity `MedicineSupplier` with composite key `(MedicineId, SupplierId)` and dual `HasOne`/`WithMany` FK mappings. | `src/PharmaStock.MVC/Models/Entities/Supplier.cs`, `src/PharmaStock.MVC/Data/PharmaStockDbContext.cs` | None. |
| M1-06 | Entity Framework Core Code First | PASS | `PharmaStockDbContext : IdentityDbContext<ApplicationUser>` configures tables, keys, indexes, decimal precision, and `SaveChangesAsync` audit timestamps. | `src/PharmaStock.MVC/Data/PharmaStockDbContext.cs` | None. |
| M1-07 | SQL Server database connection | FAIL | `PharmaStock.MVC` was switched from `UseSqlServer` to `UseMySQL` (`MySql.EntityFrameworkCore 10.0.12`) in `Program.cs` and `appsettings.json` (`127.0.0.1:3306`, schema `pharmastock`). | `src/PharmaStock.MVC/Program.cs`, `src/PharmaStock.MVC/PharmaStock.MVC.csproj`, `src/PharmaStock.MVC/appsettings.json` | Restore `Microsoft.EntityFrameworkCore.SqlServer` (`UseSqlServer`) and SQL Server migrations if SQL Server is strictly required for submission. |
| M1-08 | EF Core migrations | PASS | `InitialCreate` migration (`20261202171318_InitialCreate.cs`) and `PharmaStockDbContextModelSnapshot.cs` exist; `dotnet dotnet-ef migrations has-pending-model-changes` returned `No changes have been made to the model since the last migration.` | `src/PharmaStock.MVC/Migrations/20261202171318_InitialCreate.cs` | None (for MySQL); regenerate for SQL Server if switching back. |
| M1-09 | Repository Pattern | PASS | Generic `IRepository<T>` / `Repository<T>` plus `IMedicineRepository`, `IBatchRepository`, `IPurchaseOrderRepository`, `ISaleRepository`, and `IUnitOfWork` registered in DI. | `src/PharmaStock.MVC/Repositories/IRepository.cs`, `Repository.cs`, `IPharmaRepositories.cs`, `PharmaRepositories.cs` | None. |
| M1-10 | Service Layer | PASS | `IMedicineService`, `IBatchService`, `ISaleService`, `IReorderService`, `IReportService`, and `IStockAlertPublisher` encapsulate business logic and transactions. | `src/PharmaStock.MVC/Services/` | None. |
| M1-11 | SOLID principles | PASS | Interface-segregated repositories/services, single-responsibility FEFO (`FefoAllocator`) & reorder (`ReorderCalculator`) helpers, and constructor DI throughout. | `src/PharmaStock.MVC/Services/`, `src/PharmaStock.Shared/BusinessLogic/` | None. |
| M1-12 | Dependency Injection | PASS | Scoped registration of generic/domain repositories, `IUnitOfWork`, services, `IStockAlertPublisher`, and `AuditActionFilter` in `Program.cs`. | `src/PharmaStock.MVC/Program.cs` | None. |
| M1-13 | Data Annotations validation | PASS | `[Required]`, `[StringLength]`, `[Range]`, `[EmailAddress]`, `[Phone]`, `[Compare]`, `[DataType]` across entities and view models. | `src/PharmaStock.MVC/Models/Entities/*.cs`, `src/PharmaStock.MVC/Models/ViewModels/PharmaViewModels.cs` | None. |
| M1-14 | Client-side and server-side validation | PASS | `_ValidationScriptsPartial.cshtml` (jQuery Validate + Unobtrusive) included on form views (`Login`, `Register`, `Medicines/Create`, `Batches/Create`, `Suppliers/Create`, `Sales/Index`); controllers validate `ModelState.IsValid`. | `src/PharmaStock.MVC/Views/Shared/_ValidationScriptsPartial.cshtml`, `src/PharmaStock.MVC/Controllers/` | None. |
| M1-15 | One custom validation attribute | PASS | `FutureDateAttribute` and `DateAfterAttribute` (`ValidationAttribute` subclasses) applied to `Batch.ExpiryDate` and `BatchFormViewModel.ExpiryDate`, tested in `SharedDomainTests.CustomValidationAttributes_EnforceFutureAndAfterDates`. | `src/PharmaStock.Shared/Validation/FutureDateAttribute.cs`, `DateAfterAttribute.cs`, `tests/PharmaStock.Tests/SharedDomainTests.cs` | None. |
| M1-16 | One `IValidatableObject` implementation | PASS | `Batch.Validate` and `BatchFormViewModel.Validate` enforce `ExpiryDate > ManufacturingDate`, `SellingPrice >= PurchasePrice`, and `AvailableQuantity <= InitialQuantity`. | `src/PharmaStock.MVC/Models/Entities/Batch.cs`, `src/PharmaStock.MVC/Models/ViewModels/PharmaViewModels.cs` | None. |
| M1-17 | One Remote validation | PASS | `[Remote]` on `MedicineFormViewModel.Sku` (`MedicinesController.IsSkuAvailable`) and `BatchFormViewModel.BatchNumber` (`BatchesController.IsBatchNumberAvailable`). | `src/PharmaStock.MVC/Models/ViewModels/PharmaViewModels.cs`, `Controllers/MedicinesController.cs`, `Controllers/BatchesController.cs` | None. |
| M1-18 | Custom and attribute routing | PASS | Attribute routes on controllers/actions (`[Route("medicines")]`, `[HttpGet("expiry/{days...}")]`, `[HttpGet("/expiry-window/{days...}")]`) plus conventional custom route `preferences` in `Program.cs`. | `src/PharmaStock.MVC/Controllers/ReportsController.cs`, `MedicinesController.cs`, `Program.cs` | None. |
| M1-19 | At least one route constraint | PASS | `{days:int:range(0,365)}` in `ReportsController.Expiry` and `{id:int:min(1)}` in `MedicinesController.Details`/`Edit` and `PurchaseOrdersController.Approve`/`Receive`. | `src/PharmaStock.MVC/Controllers/ReportsController.cs`, `MedicinesController.cs`, `PurchaseOrdersController.cs` | None. |
| M1-20 | Cookies or Session | PASS | `HttpContext.Session` stores `LastSearchQuery` and `LastExpiryWindowDays`; `Response.Cookies.Append` persists `PharmaStockPageSize`. | `src/PharmaStock.MVC/Controllers/HomeController.cs`, `MedicinesController.cs`, `ReportsController.cs`, `Program.cs` | None. |
| M1-21 | One custom action filter | PASS | `AuditActionFilter : IAsyncActionFilter` registered globally in `AddControllersWithViews` to time and log actions/exceptions. | `src/PharmaStock.MVC/Filters/AuditActionFilter.cs`, `Program.cs` | Audit entries log to `ILogger` only; `AuditLogs` DB table is not populated by the filter. |
| M1-22 | At least one AJAX feature | PASS | 3 jQuery AJAX endpoints & UI handlers: `/medicines/search-ajax` (`Medicines/Index.cshtml`), `/batches/check-availability` (`Sales/Index.cshtml`), `/stock/filter-ajax` (`Stock/Index.cshtml`). | `src/PharmaStock.MVC/Controllers/MedicinesController.cs`, `BatchesController.cs`, `StockController.cs` | None. |
| M1-23 | SQL View | PARTIAL | MySQL view `vw_NearExpiryMedicines` authored in SQL script. | `database/Views/vw_NearExpiryMedicines.sql` | Not verified as executed on the live `pharmastock` MySQL database; MVC `ReportService` uses EF LINQ instead of querying this view. |
| M1-24 | Stored Procedure or SQL Function | PARTIAL | MySQL function `fn_GetMedicineAvailableStock` and stored procedure `sp_GetReorderCandidates` authored in SQL script. | `database/Procedures/sp_GetReorderCandidates.sql` | Not verified as executed in live MySQL; application code does not invoke the procedure. |
| M1-25 | SQL Trigger | PARTIAL | MySQL `AFTER UPDATE ON Batches` trigger `tr_Batches_ReorderDetection` authored in SQL script to insert into `AuditLogs`. | `database/Triggers/tr_Batches_ReorderDetection.sql` | Not verified as executed in live MySQL (`Batches` updates happen via EF Core, and no test verified DB trigger firing). |
| M1-26 | Indexes on search columns | PASS | EF Core `OnModelCreating` + `InitialCreate.cs` create indexes on `Medicines` (`Sku` unique, `Name`, `GenericName`) and `Batches` (`(MedicineId, BatchNumber)` unique, `(ExpiryDate, AvailableQuantity)`). | `src/PharmaStock.MVC/Data/PharmaStockDbContext.cs`, `Migrations/20261202171318_InitialCreate.cs` | None. |
| M1-27 | C# Generics | PASS | `IRepository<T>`, `Repository<T>`, and `CsvSerializer.Export<T>`. | `src/PharmaStock.MVC/Repositories/IRepository.cs`, `src/PharmaStock.Shared/Utilities/CsvSerializer.cs` | None. |
| M1-28 | LINQ | PASS | Extensive LINQ projections, filtering, grouping, and FEFO sorting in `FefoAllocator`, `PharmaRepositories`, `ReportService`, `ReorderService`. | `src/PharmaStock.Shared/BusinessLogic/FefoAllocator.cs`, `src/PharmaStock.MVC/Services/*.cs` | None. |
| M1-29 | Delegates or Events | PASS | `LowStockDetectedHandler` delegate and `StockAlertPublisher.LowStockDetected` event wired in `Program.cs` to `ReorderService.TryAutoGeneratePurchaseOrderAsync` and verified via Moq in `SaleService_ProcessFefoSaleAsync_DeductsEarliestBatchAndRaisesLowStockEvent`. | `src/PharmaStock.MVC/Services/StockAlertPublisher.cs`, `Program.cs`, `tests/PharmaStock.Tests/MvcServiceTests.cs` | None. |
| M1-30 | Exception handling | PASS | `GlobalExceptionMiddleware` translates `PharmaStockException` subclasses (`InsufficientStockException`, `DuplicateBatchException`, `InvalidExpiryException`, `DuplicateActivePurchaseOrderException`) and unhandled errors to JSON (AJAX/API) or `/Home/Error`. | `src/PharmaStock.MVC/Middleware/GlobalExceptionMiddleware.cs`, `src/PharmaStock.Shared/Exceptions/PharmaStockExceptions.cs` | None. |
| M1-31 | CSV import or export using file I/O | PASS | `MedicinesController.ExportCsv` (UTF-8 CSV stream) and `ImportCsv` (`IFormFile.OpenReadStream` + `StreamReader`) backed by `CsvSerializer` and verified in `SharedDomainTests` & `MvcServiceTests`. | `src/PharmaStock.MVC/Controllers/MedicinesController.cs`, `Services/MedicineService.cs`, `src/PharmaStock.Shared/Utilities/CsvSerializer.cs` | None. |
| M1-32 | Minimum 10 xUnit service-layer tests | PASS | 12 xUnit service-layer tests using `Moq` in `MvcServiceTests.cs` (+ 5 domain tests in `SharedDomainTests.cs` = 17 tests). All 17 passed in `dotnet test`. | `tests/PharmaStock.Tests/MvcServiceTests.cs`, `tests/PharmaStock.Tests/SharedDomainTests.cs` | None. |
| M1-33 | Batch-wise medicine stock entry | PASS | `BatchService.AddBatchAsync` validates expiry > manufacturing date, expiry > today, prevents duplicate `(MedicineId, BatchNumber)`, creates `Batch` + `StockMovement` atomically inside `IUnitOfWork.ExecuteInTransactionAsync`. | `src/PharmaStock.MVC/Services/BatchService.cs`, `Controllers/BatchesController.cs` | None. |
| M1-34 | FEFO (First Expiry First Out) sale logic | PASS | `SaleService.ProcessFefoSaleAsync` + `FefoAllocator.Allocate` ignore expired/empty batches, sort earliest `ExpiryDate` first, split across batches, reject insufficient total stock, save `Sale`, `SaleItem`, and `StockMovement` atomically. Verified by 5 tests. | `src/PharmaStock.Shared/BusinessLogic/FefoAllocator.cs`, `src/PharmaStock.MVC/Services/SaleService.cs`, `tests/PharmaStock.Tests/` | None. |
| M1-35 | Near-expiry report | PASS | `ReportService.GetExpiryReportAsync` + `ReorderCalculator.ClassifyExpiry` + `ReportsController.Expiry` support `0` (Expired), `7`, `30`, and `60` day buckets displaying medicine, batch, expiry date, qty, and supplier. | `src/PharmaStock.MVC/Services/ReportService.cs`, `Controllers/ReportsController.cs`, `Views/Reports/Expiry.cshtml` | None. |
| M1-36 | SQL reorder-level trigger | PARTIAL | `tr_Batches_ReorderDetection` script exists for MySQL (`AFTER UPDATE ON Batches`), while runtime auto-reorder is handled in C# (`StockAlertPublisher`). | `database/Triggers/tr_Batches_ReorderDetection.sql` | Trigger script not verified installed/executed in MySQL database. |

---

## M2 – Microservices and Cloud Audit

| ID | Requirement | Status | Evidence | File Path | Missing Work |
|---|---|---|---|---|---|
| M2-01 | At least 3 ASP.NET Core Web API services | PASS | `PharmaStock.ProductService`, `PharmaStock.StockService`, and `PharmaStock.OrderService` all compile cleanly (`dotnet build`). | `src/PharmaStock.ProductService/`, `src/PharmaStock.StockService/`, `src/PharmaStock.OrderService/` | Leftover template `WeatherForecastController.cs` / `WeatherForecast.cs` should be removed from all 3 services. |
| M2-02 | Each service has its own database | PARTIAL | Separate `DbContext`s (`ProductDbContext`, `StockDbContext`, `OrderDbContext`) and connection strings (`pharmastock_product`, `pharmastock_stock`, `pharmastock_order`). | `src/PharmaStock.ProductService/Data/ProductDbContext.cs`, `src/PharmaStock.StockService/Data/StockDbContext.cs`, `src/PharmaStock.OrderService/Data/OrderDbContext.cs` | None of the 3 services have EF Core `Migrations/`, `MigrateAsync()`/`EnsureCreated()`, or seeding; no sync mechanism populates `StockDbContext.MedicineCatalog`. |
| M2-03 | Ocelot API Gateway | PASS | `PharmaStock.ApiGateway` configures `Ocelot 25.0.3` with `ocelot.json` upstream routes `/gateway/auth/*`, `/gateway/products/*`, `/gateway/stock/*`, `/gateway/orders/*`. | `src/PharmaStock.ApiGateway/Program.cs`, `src/PharmaStock.ApiGateway/ocelot.json` | `ocelot.json` hardcodes `localhost:5101-5103` instead of service hostnames for Docker Compose. |
| M2-04 | MVC application or SPA consumes APIs | FAIL | `Select-String` confirmed `PharmaStock.MVC` contains zero `HttpClient` calls to `ApiGateway` or microservices; MVC reads/writes its own `PharmaStockDbContext` directly. | `src/PharmaStock.MVC/Program.cs`, `src/PharmaStock.MVC/Controllers/` | Refactor MVC (or add typed `HttpClient` gateway clients) so MVC consumes `ProductService`, `StockService`, and `OrderService` via `ApiGateway`. |
| M2-05 | JWT authentication | PARTIAL | `AddJwtBearer` configured in `ApiGateway` and all 3 microservices; `AuthController.IssueToken` generates HMAC-SHA256 JWTs in `Development`. | `src/PharmaStock.ProductService/Controllers/AuthController.cs`, `src/PharmaStock.ApiGateway/Program.cs`, `src/PharmaStock.*Service/Program.cs` | `AuthController.IssueToken` issues tokens for any email/role without password verification; `IssuerSigningKey` becomes `null` instead of failing fast if key is missing. |
| M2-06 | Minimum 3 roles: Admin, Pharmacist, Supplier | PASS | `Roles.Admin`, `Roles.Pharmacist`, `Roles.Supplier` defined in `PharmaConstants.cs` and enforced via `[Authorize(Roles = ...)]` in MVC & microservices. | `src/PharmaStock.Shared/Constants/PharmaConstants.cs`, `src/PharmaStock.*Service/Controllers/` | `OrderService` `GetPurchaseOrders` allows `Supplier` role without filtering rows to that supplier's ID. |
| M2-07 | Input validation | PASS | Data annotations on request/entity classes and explicit quantity/expiry/uniqueness checks in `ProductService`, `StockService`, and `OrderService` controllers. | `src/PharmaStock.ProductService/Controllers/MedicinesController.cs`, `StockService/Controllers/StockController.cs`, `OrderService/Controllers/OrdersController.cs` | Add `[Range]` attributes on `FefoDeductRequest` and `CreatePoApiRequest` DTOs. |
| M2-08 | Output encoding | PASS | Razor automatic HTML encoding in MVC views, `System.Text.Json` serialization in Web APIs, and jQuery `.text(...).html()` escaping in `site.js` & `Medicines/Index.cshtml`. | `src/PharmaStock.MVC/wwwroot/js/site.js`, `src/PharmaStock.MVC/Views/Medicines/Index.cshtml` | None. |
| M2-09 | Secure HTTP headers | PASS | `X-Content-Type-Options: nosniff` and `X-Frame-Options: DENY`/`SAMEORIGIN` applied in `MVC`, `ApiGateway`, and all 3 microservices; `Referrer-Policy` in `MVC` & `ApiGateway`. | `src/PharmaStock.MVC/Program.cs`, `src/PharmaStock.ApiGateway/Program.cs`, `src/PharmaStock.*Service/Program.cs` | Add `Content-Security-Policy` and `HSTS` on Gateway/APIs when TLS is terminated. |
| M2-10 | Azure Service Bus asynchronous event | PARTIAL | `ServiceBusEventPublisher` (StockService) and `ServiceBusReorderConsumer` (OrderService) use `Azure.Messaging.ServiceBus 7.21.0` for `stock-below-reorder`. | `src/PharmaStock.StockService/Services/ServiceBusEventPublisher.cs`, `src/PharmaStock.OrderService/Workers/ServiceBusReorderConsumer.cs` | `ServiceBus:ConnectionString` is empty locally; live Service Bus message delivery was not tested. |
| M2-11 | StockBelowReorder event creates a purchase order | PARTIAL | `ServiceBusReorderConsumer.HandleReorderEventAsync` deserializes `StockBelowReorderEvent`, checks active POs, and inserts `PurchaseOrderEntity`. | `src/PharmaStock.OrderService/Workers/ServiceBusReorderConsumer.cs` | Not tested end-to-end; sets `UnitCost = 0m` and `TotalAmount = 0m` because `StockBelowReorderEvent` lacks unit cost. |
| M2-12 | Redis cache for medicine search | PARTIAL | `ProductService` configures `AddStackExchangeRedisCache` when `ConnectionStrings:Redis` is present and caches `GET /api/medicines` via `IDistributedCache`. | `src/PharmaStock.ProductService/Program.cs`, `src/PharmaStock.ProductService/Controllers/MedicinesController.cs` | `ConnectionStrings:Redis` is empty locally (uses in-memory fallback); cache is not invalidated after `POST /api/medicines`. |
| M2-13 | Azure Function | PARTIAL | `ExpiryNotificationFunction` (`TimerTrigger("0 0 6 * * *")`) compiles under `.NET 10` Isolated Worker SDK `2.1.0`. | `functions/PharmaStock.Functions/ExpiryNotificationFunction.cs` | Not executed locally (`func` CLI missing) or in Azure; HTTP call to `/api/stock/expiring` lacks a JWT Bearer token (would receive `401`). |
| M2-14 | Durable Function or Event Grid | PARTIAL | `PurchaseOrderWorkflowFunction` (`OrchestrationTrigger`, `WaitForExternalEvent("ManagerApproval")`, `DurableTaskClient` HTTP starter) compiles cleanly. | `functions/PharmaStock.Functions/PurchaseOrderWorkflowFunction.cs` | Not executed or verified against Azure Storage / Durable Task runtime. |
| M2-15 | Dockerfile for every service | PARTIAL | 5 multi-stage Dockerfiles (`mvc`, `productservice`, `stockservice`, `orderservice`, `apigateway`) and `docker-compose.yml` exist. | `infrastructure/docker/` | Missing `Dockerfile.functions`; Docker is not installed locally so no container builds or compose runs were verified; `ocelot.json` uses `localhost` instead of Docker DNS names. |
| M2-16 | Azure Container Registry | PARTIAL | `Microsoft.ContainerRegistry/registries` defined in Bicep and `az acr login`/`docker push` defined in `ci-cd.yml`. | `infrastructure/azure/main.bicep`, `.github/workflows/ci-cd.yml` | No ACR provisioned or images pushed (`az` and `docker` not installed; no Azure subscription deployed). |
| M2-17 | Deployment to Azure | FAIL | Only `mvcApp` (`Microsoft.Web/sites`) exists in `main.bicep`; `az` CLI is absent and no live Azure deployment exists. | `infrastructure/azure/main.bicep` | Add App Service / Container App / Function App resources for all services + deploy to Azure. |
| M2-18 | Azure API Management | FAIL | Searched `infrastructure/azure/main.bicep` and repo; no `Microsoft.ApiManagement/service` Bicep resource or APIM policy/OpenAPI configuration exists. | `infrastructure/azure/main.bicep` | Add Azure API Management Bicep definition and import OpenAPI specs from microservices/Ocelot. |
| M2-19 | Postman collection | PASS | Importable v2.1 collection covering auth token generation, Redis medicine search, batch creation, FEFO deduction, near-expiry, low-stock, and PO endpoints via Ocelot. | `infrastructure/postman/PharmaStock.postman_collection.json` | None. |

---

## M3 – Automated Deployment Audit

| ID | Requirement | Status | Evidence | File Path | Missing Work |
|---|---|---|---|---|---|
| M3-01 | GitHub repository | FAIL | `git status`, `git remote -v`, `git branch -a` all returned `fatal: not a git repository (or any of the parent directories): .git`. | `d:\PharmaStock` | Run `git init`, commit codebase, and push to a GitHub repository. |
| M3-02 | Branch protection | FAIL | No `.git` repository or GitHub remote exists. | N/A | Configure branch protection rules on `main` in GitHub after pushing. |
| M3-03 | Feature branches | FAIL | No `.git` repository or branches exist. | N/A | Create feature branches (e.g., `feature/m1-mvc`, `feature/m2-microservices`) in Git. |
| M3-04 | Pull request reviews | FAIL | No `.git` repository or PR history exists. | N/A | Open PRs into `main` and require code review approval. |
| M3-05 | GitHub Actions or Azure DevOps CI/CD | PARTIAL | GitHub Actions workflow `.github/workflows/ci-cd.yml` authored with 4 jobs (`build-and-test`, `docker-build-and-push`, `deploy-development`, `deploy-production`). | `.github/workflows/ci-cd.yml` | Never executed on GitHub Actions because no GitHub repository exists. |
| M3-06 | Build stage | PARTIAL | `build-and-test` runs `dotnet restore PharmaStock.slnx` and `dotnet build ... --configuration Release`; verified locally with `dotnet build`, not on GitHub runner. | `.github/workflows/ci-cd.yml` (L25-30) | Run in GitHub Actions; also build `PharmaStock.Functions` Docker/artifact if deploying Functions. |
| M3-07 | Test stage | PARTIAL | `build-and-test` runs `dotnet test tests/PharmaStock.Tests/PharmaStock.Tests.csproj`; all 17 tests pass locally, not yet run in CI. | `.github/workflows/ci-cd.yml` (L31-32) | Execute on GitHub Actions runner. |
| M3-08 | Docker build | PARTIAL | `docker-build-and-push` builds 5 Dockerfiles in a loop; Docker is not installed locally so container builds are unverified. | `.github/workflows/ci-cd.yml` (L55-61) | Verify Docker builds locally or in GitHub Actions. |
| M3-09 | Push to Azure Container Registry | PARTIAL | Uses `azure/login@v2` (OIDC) + `az acr login` + `docker push` to `$ACR_NAME.azurecr.io`; never executed. | `.github/workflows/ci-cd.yml` (L45-61) | Provision ACR and run workflow with OIDC secrets/vars. |
| M3-10 | Dev deployment | PARTIAL | `deploy-development` job targets `environment: Development` and deploys `pharmastock-mvc` via `az webapp config container set`. | `.github/workflows/ci-cd.yml` (L63-79) | Only deploys `mvc`, omitting `productservice`, `stockservice`, `orderservice`, `apigateway`, and `functions`. |
| M3-11 | Approval before production | PARTIAL | `deploy-production` specifies `environment: Production` (`needs: deploy-development`). | `.github/workflows/ci-cd.yml` (L80-83) | Configure Required Reviewers on the `Production` environment in GitHub Settings. |
| M3-12 | Production deployment | PARTIAL | `deploy-production` runs `az webapp config container set` for `PROD_MVC_APP`. | `.github/workflows/ci-cd.yml` (L80-95) | Deploy all microservices, Gateway, and Functions; never executed. |
| M3-13 | Azure Key Vault | PARTIAL | `Microsoft.KeyVault/vaults` and `Jwt--SigningKey` secret defined in `main.bicep`; `Select-String` confirmed no `AddAzureKeyVault` call exists in any `.NET` `Program.cs`. | `infrastructure/azure/main.bicep` (L32-40, L120-124) | Add `Azure.Extensions.AspNetCore.Configuration.Secrets` + `Azure.Identity` and wire `AddAzureKeyVault` in `Program.cs` (for non-dev/cloud environments). |
| M3-14 | Secrets stored securely | PASS | No hardcoded DB passwords, Service Bus strings, or JWT keys in source/config; `ConnectionStringHelper` reads `dotnet user-secrets` / env vars. | `src/PharmaStock.Shared/Utilities/ConnectionStringHelper.cs`, `src/PharmaStock.MVC/appsettings.json` | None. |
| M3-15 | Managed Identity | PARTIAL | `mvcApp` uses `identity: { type: 'SystemAssigned' }` and `acrUseManagedIdentityCreds: true` in `main.bicep`; `ci-cd.yml` uses OIDC federated login. | `infrastructure/azure/main.bicep` (L106-118), `.github/workflows/ci-cd.yml` | Add RBAC role assignments (`Key Vault Secrets User`, `AcrPull`, `App Configuration Data Reader`) in `main.bicep`. |
| M3-16 | Azure App Configuration | PARTIAL | `Microsoft.AppConfiguration/configurationStores` defined in `main.bicep`; `Select-String` confirmed no `AddAzureAppConfiguration` call exists in any `.NET` `Program.cs`. | `infrastructure/azure/main.bicep` (L42-46) | Add `Microsoft.Azure.AppConfiguration.AspNetCore` + `Microsoft.FeatureManagement.AspNetCore` and load App Config in `Program.cs`. |
| M3-17 | At least one feature flag | PARTIAL | `FeatureFlags.SupplierAutoOrdering` constant, `ProductService/appsettings.json` `"FeatureManagement": { "SupplierAutoOrdering": true }`, and Bicep `.appconfig.featureflag~2FSupplierAutoOrdering` exist, but `IFeatureManager` is never checked in `ReorderService` or `ServiceBusReorderConsumer`. | `src/PharmaStock.Shared/Constants/PharmaConstants.cs`, `src/PharmaStock.ProductService/appsettings.json`, `infrastructure/azure/main.bicep` (L48-55) | Inject `IFeatureManager` in `ReorderService` / `OrderService` to gate auto-PO creation on `SupplierAutoOrdering`. |
| M3-18 | README | PASS | Comprehensive `README.md` covering structure, MySQL/EF setup, User Secrets, microservices, AI scripts, and CI/CD. | `README.md` | Note: update `README.md` if reverting to SQL Server. |
| M3-19 | Architecture diagram | PASS | Mermaid architecture diagrams present in `README.md` and `docs/Architecture.md`. | `README.md`, `docs/Architecture.md` | Update `Architecture.md` DB labels if keeping MySQL (currently says SQL Server). |
| M3-20 | Application run instructions | PASS | Step-by-step local run commands for `MVC`, microservices, `ApiGateway`, tests, and AI scripts documented in `README.md`. | `README.md` | None. |

---

## M4 – GitHub Copilot and Agentic AI Audit

| ID | Requirement | Status | Evidence | File Path | Missing Work |
|---|---|---|---|---|---|
| M4-01 | Evidence of GitHub Copilot usage | FAIL | No `.github/copilot-instructions.md`, Copilot chat export, or Git commit co-author/usage metadata exists in the workspace. | `d:\PharmaStock` | Add verifiable Copilot usage evidence (e.g., `.github/copilot-instructions.md`, Copilot Chat screenshots/notes in `docs/`, PR/commit history). |
| M4-02 | Copilot-generated unit tests | NOT VERIFIED | 17 passing xUnit tests exist (`MvcServiceTests.cs`, `SharedDomainTests.cs`), but no verifiable Copilot attribution exists in repo/git. | `tests/PharmaStock.Tests/MvcServiceTests.cs` | Document/capture Copilot test generation evidence. |
| M4-03 | Copilot refactoring | NOT VERIFIED | `FefoAllocator` and `ReorderCalculator` demonstrate clean refactoring into `PharmaStock.Shared`, but no Copilot provenance exists. | `src/PharmaStock.Shared/BusinessLogic/` | Document/capture Copilot refactoring evidence. |
| M4-04 | Copilot documentation | NOT VERIFIED | `README.md` and `docs/*.md` exist, but no Copilot provenance exists. | `README.md`, `docs/*.md` | Document/capture Copilot documentation evidence. |
| M4-05 | Copilot Chat debugging | FAIL | No Copilot Chat debugging log, summary, or evidence exists in the workspace. | N/A | Capture Copilot Chat debugging session evidence in `docs/`. |
| M4-06 | M365 Copilot or RAG agent | PASS | Python TF-IDF/Azure AI Search RAG retriever (`rag_retriever.py`) + built-in MVC `AiAssistantController` (`/ai-assistant`). | `ai-agent/RAG/rag_retriever.py`, `src/PharmaStock.MVC/Controllers/AiAssistantController.cs` | None. |
| M4-07 | RAG grounded in project documents | PASS | 5 pharmacy SOP documents (`01_ExpiryManagementGuidelines.md`..`05_InventoryFAQs.md`) exist; running `python ai-agent/RAG/rag_retriever.py` retrieved relevant policy sections (`05_InventoryFAQs.md`, `02_ReorderingProcedures.md`). | `ai-agent/RAG/documents/*.md`, `ai-agent/RAG/rag_retriever.py` | Wire `AiAssistantController` to invoke real semantic/snippet retrieval instead of listing `.md` filenames only. |
| M4-08 | At least 2 REST endpoints exposed as an MCP server | PARTIAL | `ai-agent/MCPServer/server.py` implements stdio JSON-RPC 2.0 MCP tools `get_expiring_medicines` and `get_low_stock_medicines` calling `ApiGateway` (`/gateway/stock/expiring`, `/gateway/stock/low-stock`). `tools/list` executed cleanly. | `ai-agent/MCPServer/server.py` | Live `tools/call` against running `ApiGateway` -> `StockService` was not executed/verified. |
| M4-09 | Microsoft Foundry agent | PARTIAL | `ai-agent/FoundryAgent/agent.py` implements `run_foundry_analysis` targeting `AZURE_AI_FOUNDRY_ENDPOINT` `/agents/runs` with local fallback. | `ai-agent/FoundryAgent/agent.py` | Not executed against a live Microsoft Foundry project/endpoint; uses custom REST payload rather than official `azure-ai-projects` SDK. |
| M4-10 | Foundry agent uses MCP tools | PARTIAL | `agent.py` passes `TOOLS_METADATA` and calls `get_expiring_medicines`/`get_low_stock_medicines` locally in Python before posting to Foundry. | `ai-agent/FoundryAgent/agent.py` | Implement true MCP client-server invocation / tool-calling loop with Foundry agent runtime. |
| M4-11 | Agent completes a real end-to-end task | PARTIAL | MVC `AiAssistantController` answers *"Which medicines expire this month and what should we reorder?"* using live `pharmastock` DB data (`IReportService`, `IReorderService`); standalone `FoundryAgent/agent.py` was not run live against Gateway/Foundry. | `src/PharmaStock.MVC/Controllers/AiAssistantController.cs`, `ai-agent/FoundryAgent/agent.py` | Run and verify live `FoundryAgent -> MCPServer -> ApiGateway -> StockService` end-to-end flow. |
| M4-12 | Responsible AI documentation | PASS | Covers RBAC, PII/prescription data minimization, human-in-the-loop confirmation, and grounding rules. | `docs/ResponsibleAI.md` | None. |
| M4-13 | Data access limitations | PASS | `AiAssistantController` enforces `[Authorize(Roles = "Admin,Pharmacist")]`; `MCPServer/server.py` validates `ALLOWED_ROLES = {"Admin", "Pharmacist"}` + Bearer token and omits supplier contact/cost fields. | `src/PharmaStock.MVC/Controllers/AiAssistantController.cs`, `ai-agent/MCPServer/server.py` | None. |
| M4-14 | User confirmation for sensitive actions | PASS | `AiAssistant/Index.cshtml` triggers `PharmaStock.confirmAction` modal before submitting `ConfirmReorder` POST; `FoundryAgent/agent.py` sets `requiresUserConfirmationForPurchaseOrder: True` and never auto-creates POs. | `src/PharmaStock.MVC/Views/AiAssistant/Index.cshtml`, `src/PharmaStock.MVC/Controllers/AiAssistantController.cs`, `ai-agent/FoundryAgent/agent.py` | None. |

---

## Additional Audit Reports

### 1–5. Completion Summary
- **M1 Completion:** `31 / 36` = **86.1%** (4 Partial, 1 Fail)
- **M2 Completion:** `6 / 19` = **31.6%** (10 Partial, 3 Fail)
- **M3 Completion:** `4 / 20` = **20.0%** (12 Partial, 4 Fail)
- **M4 Completion:** `5 / 14` = **35.7%** (4 Partial, 2 Fail, 3 Not Verified)
- **Overall Completion:** `46 / 89` = **51.7%**

### 6. Missing Requirements in Priority Order
1. **P0 – Git & GitHub Setup (`M3-01..M3-04`):** No `.git` repo, GitHub remote, feature branches, PR reviews, or branch protection exist.
2. **P0 – SQL Server Compliance (`M1-07`):** Assignment requires **SQL Server**, but code currently uses **MySQL 8.0** (`MySql.EntityFrameworkCore 10.0.12`).
3. **P0 – MVC Consuming Microservices via API Gateway (`M2-04`):** `PharmaStock.MVC` does not consume `ApiGateway` or the 3 microservices.
4. **P1 – Microservice Migrations, Sync & Auth (`M2-02`, `M2-05`):** `ProductService`, `StockService`, and `OrderService` lack EF Core migrations, seeding, catalog sync, and real credential verification in `AuthController`.
5. **P1 – Azure Key Vault & App Configuration Wiring (`M3-13`, `M3-16`, `M3-17`):** Cloud configuration providers and `IFeatureManager` (`SupplierAutoOrdering`) are not integrated in `.NET` startup/services.
6. **P1 – Azure API Management & Full Azure Deployment (`M2-17`, `M2-18`, `M3-10`, `M3-12`):** APIM is completely missing from `main.bicep`; Bicep and CI/CD only deploy `mvcApp`, omitting microservices, gateway, and functions.
7. **P2 – Execute SQL View/SP/Trigger (`M1-23..M1-25`, `M1-36`):** Scripts exist in `database/`, but have not been verified in the database or wired into app queries.
8. **P2 – Live Verification of Service Bus, Redis, Functions, Docker, MCP & Foundry (`M2-10..M2-16`, `M4-08..M4-11`):** Implemented in code/scripts, but unverified against live runtimes; `ExpiryNotificationFunction` lacks JWT auth header and `ocelot.json` lacks Docker hostnames.
9. **P3 – GitHub Copilot Evidence (`M4-01..M4-05`):** No `.github/copilot-instructions.md` or Copilot usage/debugging artifacts in the repository.

### 7. Build Errors and Test Failures (Verified Read-Only)
- **`dotnet build PharmaStock.slnx`:** **0 Error(s)**, **4 NuGet Advisory Warning(s)** (`NU1902` moderate and `NU1903` high on transitive `System.Security.Cryptography.Pkcs 9.0.0` via `MySql.EntityFrameworkCore` / `EF Core Design`).
- **`dotnet test --no-build` (`PharmaStock.Tests`):** **Passed: 17, Failed: 0, Skipped: 0, Total: 17** (`717 ms`).
- **Python AI Checks:** `python ai-agent/RAG/rag_retriever.py` and `tools/list` on `ai-agent/MCPServer/server.py` exited `0` cleanly.

### 8. Security Issues
1. **Unauthenticated Dev Token Issuer (`ProductService/Controllers/AuthController.cs`):** `POST /api/auth/token` issues valid JWTs in `Development` for any `Email` and `Role` (`Admin`, `Pharmacist`, `Supplier`) without password verification.
2. **Self-Registration as Admin (`Account/Register`):** `RegisterViewModel` & `AccountController.Register` allow public visitors to register directly with the `Admin` role.
3. **Missing Supplier Data Isolation (`PurchaseOrdersController.Index`, `OrdersController.GetPurchaseOrders`, `MedicinesController.ExportCsv`):** Users in the `Supplier` role can view all suppliers' purchase orders and export full medicine pricing catalogs.
4. **Silent Null JWT Signing Key (`ProductService`, `StockService`, `OrderService`, `ApiGateway`):** If `Jwt:SigningKey` / `PHARMASTOCK_JWT_KEY` is unset or `< 32` chars, `IssuerSigningKey` is `null` instead of failing startup.
5. **Unauthenticated Function-to-API Call (`ExpiryNotificationFunction.cs`):** Requests `/api/stock/expiring` without an `Authorization` header (blocked by `[Authorize]`).
6. **Transitive Vulnerable Package:** `System.Security.Cryptography.Pkcs 9.0.0` triggers `NU1902` / `NU1903`.
7. **Plain HTTP Internal Routing:** `ocelot.json` uses `DownstreamScheme: "http"` and microservices lack `UseHsts` / `UseHttpsRedirection`.

### 9. Database Design Issues
1. **SQL Server vs. MySQL Split:** App uses **MySQL 8.0** (`UseMySQL`), while `infrastructure/azure/main.bicep` still defines `Microsoft.Sql/servers` and `docs/Architecture.md` still references SQL Server (`ProductDB`, `StockDB`, `OrderDB`).
2. **No Migrations/Seeding in Microservices:** `ProductDbContext`, `StockDbContext`, and `OrderDbContext` have no `Migrations/` folder or seed logic, and `StockService.MedicineCatalog` is never synced from `ProductService`.
3. **Zero-Cost Auto-PO via Service Bus:** `StockBelowReorderEvent` lacks `UnitCost`, causing `OrderService.ServiceBusReorderConsumer` to create POs with `UnitCost = 0m` and `TotalAmount = 0m`.
4. **Unused `AuditLogs` Persistence in C#:** `AuditActionFilter` logs to `ILogger` only; `AuditLogs` table only receives rows from the unverified SQL trigger `tr_Batches_ReorderDetection`.
5. **Unused Leftover Files:** `root/root.sqlproj` and `WeatherForecast.cs` / `WeatherForecastController.cs` in the 3 microservices.

### 10. Architecture Diagram of the Existing Project

```mermaid
flowchart TB
    Browser["Browser (Admin / Pharmacist / Supplier)"] --> MVC["PharmaStock.MVC (.NET 10 + Identity)"]
    MVC -->|"Direct EF Core (MySql.EntityFrameworkCore)"| MySQL[("MySQL 8.0: pharmastock")]
    MVC -->|"Local file read (.md names)"| RAGDocs["ai-agent/RAG/documents/*.md"]

    Postman["Postman / MCP Client"] --> GW["PharmaStock.ApiGateway (Ocelot + JWT)"]
    MCP["ai-agent/MCPServer/server.py"] -.->|"REST (unverified live)"| GW
    Foundry["ai-agent/FoundryAgent/agent.py"] -.->|"Local Python calls / Foundry REST"| MCP & RAG["ai-agent/RAG/rag_retriever.py"]

    GW -->|"http://localhost:5101"| PS["ProductService"]
    GW -->|"http://localhost:5102"| SS["StockService"]
    GW -->|"http://localhost:5103"| OS["OrderService"]

    PS --> PDB[("pharmastock_product (no migrations)")]
    PS <-->|"IDistributedCache (mem fallback)"| Redis[("Redis (optional)")]
    SS --> SDB[("pharmastock_stock (no migrations)")]
    OS --> ODB[("pharmastock_order (no migrations)")]

    SS -.->|"ServiceBusEventPublisher"| SB["Azure Service Bus (unconfigured)"]
    SB -.->|"ServiceBusReorderConsumer"| OS
    FN["PharmaStock.Functions (Timer + Durable, unrun)"] -.->|"Missing JWT header"| SS
```

### 11. Exact List of Changes Needed for 100% Compliance
1. **Version Control & GitHub:** Initialize Git (`git init`), push to GitHub, create feature branches, configure `main` branch protection + PR review requirement, and configure `Development` & `Production` (with Required Reviewers) environments in GitHub.
2. **Database Alignment:** Decide between reverting to `Microsoft.EntityFrameworkCore.SqlServer` (`UseSqlServer` + SQL Server migrations + T-SQL scripts) to match the assignment rule, OR updating `main.bicep` and `docs/Architecture.md` to Azure Database for MySQL; add EF Core migrations and seeders to `ProductService`, `StockService`, and `OrderService`; execute `database/Views/`, `Procedures/`, `Triggers/` against the target DB and verify them.
3. **MVC-to-Gateway Integration:** Configure typed `HttpClient` services in `PharmaStock.MVC` calling `PharmaStock.ApiGateway` (or document/add an API-backed mode) so the frontend actually consumes the microservices.
4. **Microservice & Event Fixes:**
   - Add `UnitCost` to `StockBelowReorderEvent`; add catalog sync (`MedicineCreatedEvent`) between `ProductService` and `StockService`.
   - Invalidate Redis cache on `POST /api/medicines`.
   - Remove `WeatherForecast*` template files and `root/root.sqlproj`.
   - Add `Dockerfile.functions` and an `ocelot.docker.json` (using Docker Compose service names `productservice`, `stockservice`, `orderservice`).
5. **Security Fixes:**
   - Restrict `AccountController.Register` so public registration cannot assign `Admin`.
   - Filter `PurchaseOrders` by `SupplierId` when caller is in `Supplier` role and restrict `ExportCsv` to `Admin,Pharmacist`.
   - Replace dev-only `AuthController.IssueToken` with real Identity credential verification and fail fast on missing `Jwt:SigningKey`.
   - Attach a service/managed-identity token in `ExpiryNotificationFunction`.
   - Upgrade/pin `System.Security.Cryptography.Pkcs` (`>= 9.0.1` / `10.x`) if compatible to eliminate `NU1902`/`NU1903`.
6. **Cloud & DevOps Wiring:**
   - Add `Azure.Extensions.AspNetCore.Configuration.Secrets` (`AddAzureKeyVault`) and `Microsoft.Azure.AppConfiguration.AspNetCore` + `IFeatureManager` (`SupplierAutoOrdering`) to `.NET` `Program.cs` & `ReorderService`.
   - Add `Microsoft.ApiManagement/service`, all microservice/gateway/function apps, and Key Vault RBAC assignments to `infrastructure/azure/main.bicep`, update `ci-cd.yml` to deploy all containers, and run a real Azure deployment.
7. **AI & Copilot Completion:**
   - Wire `AiAssistantController` to `rag_retriever.py` (or C# vector retrieval) for real snippet grounding, verify `FoundryAgent -> MCPServer -> ApiGateway -> StockService` live end-to-end, and document GitHub Copilot evidence (`.github/copilot-instructions.md` + Copilot Chat/test/refactoring notes in `docs/`).
