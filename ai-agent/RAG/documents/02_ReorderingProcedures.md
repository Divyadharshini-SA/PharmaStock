# Automated & Manual Reordering Procedures (SOP-02)

## 1. Reorder Thresholds
- Every active medicine defines a `ReorderLevel` and a `TargetStockLevel`.
- Available stock counts **only non-expired batches** (`ExpiryDate > Today`).

## 2. Suggested Quantity Formula
`SuggestedReorderQuantity = TargetStockLevel - AvailableStock` (minimum `2 * ReorderLevel - AvailableStock` if `TargetStockLevel <= ReorderLevel`).

## 3. Duplicate Order Prevention
- Before creating a new Purchase Order, verify no active Purchase Order (`Draft`, `PendingApproval`, `Approved`, `Ordered`, or `PartiallyReceived`) already covers that medicine.

## 4. Human-in-the-Loop AI Guardrail
- AI assistants may calculate low-stock lists and suggest reorder quantities, **but must never create or send a Purchase Order without explicit confirmation from an Admin or Pharmacist**.
