using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PharmaStock.OrderService.Data;
using PharmaStock.Shared.Constants;
using PharmaStock.Shared.DTOs;
using PharmaStock.Shared.Enums;

namespace PharmaStock.OrderService.Controllers;

[ApiController]
[Route("api/orders")]
[Authorize]
public sealed class OrdersController : ControllerBase
{
    private readonly OrderDbContext _db;

    public OrdersController(OrderDbContext db) => _db = db;

    [HttpGet("sales")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Pharmacist}")]
    public async Task<IActionResult> GetSales([FromQuery] int count = 50, CancellationToken ct = default)
    {
        var sales = await _db.Sales.AsNoTracking()
            .Include(s => s.Items)
            .OrderByDescending(s => s.SaleDateUtc)
            .Take(Math.Clamp(count, 1, 200))
            .ToListAsync(ct);

        var result = sales.Select(s => new SaleRecordDto(
            s.Id,
            s.InvoiceNumber,
            s.CustomerName,
            s.TotalAmount,
            s.Status,
            s.SaleDateUtc,
            s.Items.Select(i => new SaleItemRecordDto(i.Id, i.MedicineId, i.BatchId, i.Quantity, i.UnitPrice, i.LineTotal)).ToList()))
            .ToList();

        return Ok(result);
    }

    [HttpPost("sales")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Pharmacist}")]
    public async Task<IActionResult> RecordSale([FromBody] RecordSaleApiRequest req, CancellationToken ct)
    {
        if (req.Items is null || req.Items.Count == 0)
        {
            return BadRequest(new { message = "Sale must include at least one item." });
        }

        var sale = new SaleEntity
        {
            InvoiceNumber = string.IsNullOrWhiteSpace(req.InvoiceNumber)
                ? $"INV-{DateTime.UtcNow:yyyyMMddHHmmss}-{Random.Shared.Next(100, 999)}"
                : req.InvoiceNumber.Trim(),
            CustomerName = req.CustomerName?.Trim(),
            TotalAmount = req.Items.Sum(i => i.LineTotal),
            Status = SaleStatus.Completed,
            SaleDateUtc = DateTime.UtcNow,
            Items = req.Items.Select(i => new SaleItemEntity
            {
                MedicineId = i.MedicineId,
                BatchId = i.BatchId,
                Quantity = i.Quantity,
                UnitPrice = i.UnitPrice,
                LineTotal = i.LineTotal
            }).ToList()
        };

        _db.Sales.Add(sale);
        await _db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(GetSales), new { id = sale.Id }, new SaleRecordDto(
            sale.Id, sale.InvoiceNumber, sale.CustomerName, sale.TotalAmount, sale.Status, sale.SaleDateUtc,
            sale.Items.Select(i => new SaleItemRecordDto(i.Id, i.MedicineId, i.BatchId, i.Quantity, i.UnitPrice, i.LineTotal)).ToList()));
    }

    [HttpGet("purchase-orders")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Pharmacist},{Roles.Supplier}")]
    public async Task<IActionResult> GetPurchaseOrders(CancellationToken ct)
    {
        var query = _db.PurchaseOrders.AsNoTracking().Include(p => p.Items).AsQueryable();

        // Enforce strict Supplier data isolation: Suppliers can view ONLY their own purchase orders.
        if (User.IsInRole(Roles.Supplier) && !User.IsInRole(Roles.Admin) && !User.IsInRole(Roles.Pharmacist))
        {
            var supClaim = User.FindFirst(Roles.SupplierIdClaim)?.Value;
            if (!int.TryParse(supClaim, out int supplierId) || supplierId <= 0)
            {
                return Forbid();
            }

            query = query.Where(po => po.SupplierId == supplierId);
        }

        var list = await query.OrderByDescending(p => p.CreatedAtUtc).ToListAsync(ct);
        return Ok(list.Select(MapPoDto).ToList());
    }

    [HttpPost("purchase-orders")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Pharmacist}")]
    public async Task<IActionResult> CreatePurchaseOrder([FromBody] CreatePurchaseOrderApiRequest req, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var activeStatuses = new[]
        {
            PurchaseOrderStatus.Draft, PurchaseOrderStatus.PendingApproval,
            PurchaseOrderStatus.Approved, PurchaseOrderStatus.Ordered, PurchaseOrderStatus.PartiallyReceived
        };

        bool duplicate = await _db.PurchaseOrders.AnyAsync(
            po => activeStatuses.Contains(po.Status) && po.Items.Any(i => i.MedicineId == req.MedicineId),
            ct);

        if (duplicate)
        {
            return Conflict(new { message = $"An active Purchase Order already exists for medicine #{req.MedicineId}." });
        }

        var po = new PurchaseOrderEntity
        {
            OrderNumber = $"PO-{DateTime.UtcNow:yyyyMMddHHmmss}-{Random.Shared.Next(100, 999)}",
            SupplierId = req.SupplierId,
            Status = PurchaseOrderStatus.PendingApproval,
            TotalAmount = req.UnitCost * req.Quantity,
            Notes = req.Notes,
            Items =
            {
                new PurchaseOrderItemEntity
                {
                    MedicineId = req.MedicineId,
                    OrderedQuantity = req.Quantity,
                    UnitCost = req.UnitCost
                }
            }
        };

        _db.PurchaseOrders.Add(po);
        await _db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(GetPurchaseOrders), new { id = po.Id }, MapPoDto(po));
    }

    [HttpPost("purchase-orders/{id:int:min(1)}/approve")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> ApprovePurchaseOrder(int id, CancellationToken ct)
    {
        var po = await _db.PurchaseOrders.Include(p => p.Items).FirstOrDefaultAsync(p => p.Id == id, ct);
        if (po is null)
        {
            return NotFound();
        }

        po.Status = PurchaseOrderStatus.Approved;
        await _db.SaveChangesAsync(ct);
        return Ok(MapPoDto(po));
    }

    [HttpPost("purchase-orders/{id:int:min(1)}/receive")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Pharmacist}")]
    public async Task<IActionResult> ReceivePurchaseOrder(int id, CancellationToken ct)
    {
        var po = await _db.PurchaseOrders.Include(p => p.Items).FirstOrDefaultAsync(p => p.Id == id, ct);
        if (po is null)
        {
            return NotFound();
        }

        if (po.Status is PurchaseOrderStatus.Received or PurchaseOrderStatus.Cancelled)
        {
            return BadRequest(new { message = $"Purchase Order {po.OrderNumber} is already {po.Status}." });
        }

        foreach (var item in po.Items)
        {
            item.ReceivedQuantity = item.OrderedQuantity;
        }

        po.Status = PurchaseOrderStatus.Received;
        await _db.SaveChangesAsync(ct);
        return Ok(MapPoDto(po));
    }

    [HttpGet("summary")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Pharmacist},{Roles.Supplier}")]
    public async Task<IActionResult> GetSummary(CancellationToken ct)
    {
        bool isSupplierOnly = User.IsInRole(Roles.Supplier)
            && !User.IsInRole(Roles.Admin)
            && !User.IsInRole(Roles.Pharmacist);

        var poQuery = _db.PurchaseOrders.AsNoTracking().Where(p =>
            p.Status == PurchaseOrderStatus.PendingApproval
            || p.Status == PurchaseOrderStatus.Approved
            || p.Status == PurchaseOrderStatus.Ordered);

        if (isSupplierOnly)
        {
            var supClaim = User.FindFirst(Roles.SupplierIdClaim)?.Value;
            if (!int.TryParse(supClaim, out int supplierId) || supplierId <= 0)
            {
                return Ok(new OrderSummaryDto(0, 0m));
            }
            int supplierPending = await poQuery.CountAsync(p => p.SupplierId == supplierId, ct);
            // Protect sales figures from Supplier role
            return Ok(new OrderSummaryDto(supplierPending, 0m));
        }

        int pendingPos = await poQuery.CountAsync(ct);
        decimal totalSales = await _db.Sales.AsNoTracking()
            .Where(s => s.Status == SaleStatus.Completed)
            .SumAsync(s => (decimal?)s.TotalAmount, ct) ?? 0m;

        return Ok(new OrderSummaryDto(pendingPos, totalSales));
    }

    private static PurchaseOrderRecordDto MapPoDto(PurchaseOrderEntity po)
        => new(
            po.Id,
            po.OrderNumber,
            po.SupplierId,
            po.Status,
            po.TotalAmount,
            po.Notes,
            po.CreatedAtUtc,
            po.Items.Select(i => new PurchaseOrderItemRecordDto(i.Id, i.MedicineId, i.OrderedQuantity, i.ReceivedQuantity, i.UnitCost)).ToList());
}
