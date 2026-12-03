# PharmaStock Responsible AI & Governance Policy

## 1. Purpose
PharmaStock integrates an AI Pharmacy Assistant (Microsoft Foundry Agent + RAG + MCP Server) to help staff analyze near-expiry stock and reorder needs without compromising patient privacy, clinical safety, or inventory integrity.

## 2. Core Guardrails

### A. Role-Based Data Access (RBAC)
- Only **Admin** and **Pharmacist** roles may invoke the AI Assistant and MCP inventory tools (`get_expiring_medicines`, `get_low_stock_medicines`).
- **Supplier** accounts are blocked from accessing sales figures, patient/prescription references, or cross-supplier pricing.
- Every MCP tool call validates the caller's JWT/role claims before querying backend services.

### B. Data Minimization & Privacy
- Patient names, prescription references, and user credentials are **never** indexed into RAG documents or sent in AI prompts.
- Supplier contact emails and internal cost margins are omitted unless explicitly required for an approved Purchase Order workflow.

### C. Human-in-the-Loop Confirmation for Mutations
- The AI Assistant operates in **read-and-recommend** mode.
- The AI Agent is strictly prohibited from directly deducting stock, editing batches, or sending Purchase Orders autonomously.
- Creating a Purchase Order from an AI recommendation requires explicit confirmation (`Confirm & Create PO`) by an authenticated **Admin** or **Pharmacist**, followed by standard backend validation and duplicate-PO checks.

### D. Grounding & Transparency
- Recommendations cite live SQL Server batch/stock quantities alongside grounded policy documents in `ai-agent/RAG/documents/` (`01_ExpiryManagementGuidelines.md`, `02_ReorderingProcedures.md`, `03_MedicineHandlingManual.md`, `04_PharmacyPolicies.md`, `05_InventoryFAQs.md`).
- When data is missing or SQL Server is unavailable, the assistant reports the gap rather than fabricating inventory counts.
