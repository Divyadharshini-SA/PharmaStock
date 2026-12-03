using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PharmaStock.OrderService.Data;
using PharmaStock.Shared.Constants;
using PharmaStock.Shared.Enums;

namespace PharmaStock.OrderService.Controllers;

public sealed record CreatePoApiRequest(int MedicineId, int SupplierId, int Quantity, decimal UnitCost, string? Notes);

[ApiController]
[Route("api/orders")]
[Authorize]
public sealed class OrdersController : ControllerBase
{
    private readonly OrderDbContext _db;

    public OrdersController(OrderDbContext db) => _db = db;

    [HttpGet("sales")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Pharmacist}")]
    public async Task<IActionResult> GetSales(CancellationToken ct)
        => Ok(await _db.Sales.AsNoTracking().Include(s => s.Items).OrderByDescending(s => s.SaleDateUtc).Take(50).ToListAsync(ct));

    [HttpGet("purchase-orders")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Pharmacist},{Roles.Supplier}")]
    public async Task<IActionResult> GetPurchaseOrders(CancellationToken ct)
        => Ok(await _db.PurchaseOrders.AsNoTracking().Include(p => p.Items).OrderByDescending(p => p.CreatedAtUtc).ToListAsync(ct));

    [HttpPost("purchase-orders")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Pharmacist}")]
    public async Task<IActionResult> CreatePurchaseOrder([FromBody] CreatePoApiRequest req, CancellationToken ct)
    {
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
        return CreatedAtAction(nameof(GetPurchaseOrders), new { id = po.Id }, po);
    }
}
