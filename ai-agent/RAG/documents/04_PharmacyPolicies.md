# Pharmacy Inventory & Compliance Policy (SOP-04)

## 1. Role-Based Access Control (RBAC)
- **Admin:** Full system access, supplier management, user management, Purchase Order approval.
- **Pharmacist:** Medicine & batch management, FEFO sales dispensing, expiry/stock reports, AI assistant queries, Purchase Order creation/receiving.
- **Supplier:** Read-only access to assigned Purchase Orders and delivery schedules; restricted from viewing patient sales or internal pricing margins.

## 2. Data Protection & Auditability
- All stock-changing operations execute inside database transactions.
- Passwords are hashed using ASP.NET Core Identity; APIs enforce JWT bearer validation; MVC forms enforce CSRF tokens.
