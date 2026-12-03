# PharmaStock API Reference

All microservice APIs sit behind **PharmaStock.ApiGateway (Ocelot)** and require a **JWT Bearer Token** (except `/api/auth/token` in Development/demo mode).

## Authentication
| Method | Gateway Path | Role | Description |
| :--- | :--- | :--- | :--- |
| `POST` | `/gateway/auth/token` | Public | Issues signed JWT (configurable signing key via Key Vault / User Secrets) for testing APIs & Postman. |

## Product Service (`ProductDB` + Redis)
| Method | Gateway Path | Roles | Description |
| :--- | :--- | :--- | :--- |
| `GET` | `/gateway/products/medicines?q=...` | Admin, Pharmacist, Supplier | Cached medicine search (Redis). |
| `GET` | `/gateway/products/medicines/{id}` | Admin, Pharmacist, Supplier | Get medicine by ID. |
| `POST` | `/gateway/products/medicines` | Admin, Pharmacist | Create medicine. |
| `GET` | `/gateway/products/suppliers` | Admin, Pharmacist | List suppliers. |

## Stock Service (`StockDB` + Service Bus Publisher)
| Method | Gateway Path | Roles | Description |
| :--- | :--- | :--- | :--- |
| `GET` | `/gateway/stock/batches` | Admin, Pharmacist | List batches. |
| `POST` | `/gateway/stock/batches` | Admin, Pharmacist | Add batch (validates duplicate batch & expiry). |
| `POST` | `/gateway/stock/fefo-deduct` | Admin, Pharmacist | Execute atomic FEFO deduction & publish `StockBelowReorderEvent` if threshold hit. |
| `GET` | `/gateway/stock/expiring?days=30` | Admin, Pharmacist | Near-expiry report (7/30/60/expired). |
| `GET` | `/gateway/stock/low-stock` | Admin, Pharmacist | Low-stock reorder candidates. |

## Order Service (`OrderDB` + Service Bus Consumer)
| Method | Gateway Path | Roles | Description |
| :--- | :--- | :--- | :--- |
| `GET` | `/gateway/orders/sales` | Admin, Pharmacist | Recent sales. |
| `POST` | `/gateway/orders/sales` | Admin, Pharmacist | Record sale. |
| `GET` | `/gateway/orders/purchase-orders` | Admin, Pharmacist, Supplier | List purchase orders. |
| `POST` | `/gateway/orders/purchase-orders` | Admin, Pharmacist | Create purchase order (prevents duplicate active PO). |
