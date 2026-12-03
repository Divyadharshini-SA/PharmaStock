# Pharmacy Expiry Management & FEFO Policy (SOP-01)

## 1. Purpose
Establish mandatory First-Expiry-First-Out (FEFO) dispensing and expiry-bucket monitoring across all PharmaStock pharmacy locations.

## 2. Mandatory FEFO Rules
1. Dispensing staff must always select eligible, non-expired batches with `AvailableQuantity > 0`.
2. Eligible batches must be sorted in ascending order by `ExpiryDate` (earliest valid expiry first).
3. Batches with `ExpiryDate <= Today` are strictly blocked from sale and must be segregated for `ExpiryWriteOff`.
4. If the earliest batch cannot satisfy the requested sale quantity, the remaining quantity must be allocated from the next earliest-expiring batch atomically.

## 3. Expiry Monitoring Buckets
- **Expired (`<= 0` days):** Immediate quarantine; block sales; log write-off movement.
- **Critical (`1–7` days):** Prioritize return-to-supplier negotiation or urgent clinical review.
- **Near Expiry (`8–30` days):** Flag in monthly expiry report; prioritize FEFO dispensing; notify purchasing.
- **Watch (`31–60` days):** Monitor weekly turnover vs. remaining shelf life.
