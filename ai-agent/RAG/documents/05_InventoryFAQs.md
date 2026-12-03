# PharmaStock Inventory FAQs (SOP-05)

**Q1: Why does PharmaStock exclude expired batches from available stock?**  
Expired medicines cannot legally or safely be dispensed. Excluding them prevents false stock availability and triggers accurate reorder alerts.

**Q2: What happens if a sale spans two batches?**  
PharmaStock's FEFO engine splits the sale across the earliest-expiring batch and the next batch, recording individual `SaleItem` and `StockMovement` rows inside a single atomic transaction.

**Q3: Why did the system not create a second Purchase Order when stock dropped again?**  
To prevent over-ordering, PharmaStock checks for existing active Purchase Orders before creating a new one.
