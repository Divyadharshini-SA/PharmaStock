using Microsoft.EntityFrameworkCore;
using PharmaStock.MVC.Data;
using PharmaStock.MVC.Models.Entities;
using PharmaStock.Shared.Enums;

namespace PharmaStock.MVC.Repositories;

public sealed class UnitOfWork : IUnitOfWork
{
    private readonly PharmaStockDbContext _context;

    public UnitOfWork(PharmaStockDbContext context)
    {
        _context = context;
    }

    public async Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken ct = default)
    {
        if (!_context.Database.IsRelational())
        {
            await action(ct);
            return;
        }

        await using var transaction = await _context.Database.BeginTransactionAsync(ct);
        try
        {
            await action(ct);
            await transaction.CommitAsync(ct);
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            throw;
        }
    }

    public Task<int> SaveChangesAsync(CancellationToken ct = default)
        => _context.SaveChangesAsync(ct);
}

public sealed class MedicineRepository : Repository<Medicine>, IMedicineRepository
{
    public MedicineRepository(PharmaStockDbContext context) : base(context) { }

    public async Task<IReadOnlyList<Medicine>> SearchWithDetailsAsync(
        string? query, int? categoryId, CancellationToken ct = default)
    {
        var q = Set.AsNoTracking()
            .Include(m => m.Category)
            .Include(m => m.Batches)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            q = q.Where(m => m.Name.Contains(term) || m.GenericName.Contains(term) || m.Sku.Contains(term));
        }

        if (categoryId.HasValue && categoryId.Value > 0)
        {
            q = q.Where(m => m.CategoryId == categoryId.Value);
        }

        return await q.OrderBy(m => m.Name).ToListAsync(ct);
    }

    public async Task<Medicine?> GetByIdWithDetailsAsync(int id, CancellationToken ct = default)
        => await Set.Include(m => m.Category)
                    .Include(m => m.Batches)
                        .ThenInclude(b => b.Supplier)
                    .Include(m => m.MedicineSuppliers)
                        .ThenInclude(ms => ms.Supplier)
                    .FirstOrDefaultAsync(m => m.Id == id, ct);

    public async Task<IReadOnlyList<Medicine>> GetAllWithBatchesAndSuppliersAsync(CancellationToken ct = default)
        => await Set.AsNoTracking()
                    .Include(m => m.Category)
                    .Include(m => m.Batches)
                    .Include(m => m.MedicineSuppliers)
                        .ThenInclude(ms => ms.Supplier)
                    .OrderBy(m => m.Name)
                    .ToListAsync(ct);
}

public sealed class BatchRepository : Repository<Batch>, IBatchRepository
{
    public BatchRepository(PharmaStockDbContext context) : base(context) { }

    public async Task<IReadOnlyList<Batch>> GetAllWithDetailsAsync(int? medicineId = null, CancellationToken ct = default)
    {
        var q = Set.AsNoTracking()
            .Include(b => b.Medicine)
            .Include(b => b.Supplier)
            .AsQueryable();

        if (medicineId.HasValue && medicineId.Value > 0)
        {
            q = q.Where(b => b.MedicineId == medicineId.Value);
        }

        return await q.OrderBy(b => b.ExpiryDate).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Batch>> GetEligibleBatchesForMedicineAsync(
        int medicineId, DateOnly asOfDate, CancellationToken ct = default)
        => await Set
            .Where(b => b.MedicineId == medicineId && b.AvailableQuantity > 0 && b.ExpiryDate > asOfDate)
            .OrderBy(b => b.ExpiryDate)
            .ThenBy(b => b.Id)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Batch>> GetBatchesExpiringUpToAsync(DateOnly maxDateInclusive, CancellationToken ct = default)
        => await Set.AsNoTracking()
            .Include(b => b.Medicine)
            .Include(b => b.Supplier)
            .Where(b => b.AvailableQuantity > 0 && b.ExpiryDate <= maxDateInclusive)
            .OrderBy(b => b.ExpiryDate)
            .ToListAsync(ct);

    public Task<bool> BatchExistsAsync(int medicineId, string batchNumber, CancellationToken ct = default)
    {
        var normalized = batchNumber.Trim();
        return Set.AnyAsync(b => b.MedicineId == medicineId && b.BatchNumber == normalized, ct);
    }
}

public sealed class PurchaseOrderRepository : Repository<PurchaseOrder>, IPurchaseOrderRepository
{
    public PurchaseOrderRepository(PharmaStockDbContext context) : base(context) { }

    public async Task<IReadOnlyList<PurchaseOrder>> GetAllWithDetailsAsync(int? supplierId = null, CancellationToken ct = default)
    {
        var q = Set.AsNoTracking()
            .Include(po => po.Supplier)
            .Include(po => po.Items)
                .ThenInclude(i => i.Medicine)
            .AsQueryable();

        if (supplierId.HasValue && supplierId.Value > 0)
        {
            q = q.Where(po => po.SupplierId == supplierId.Value);
        }

        return await q.OrderByDescending(po => po.CreatedAtUtc).ToListAsync(ct);
    }

    public async Task<PurchaseOrder?> GetByIdWithItemsAsync(int id, CancellationToken ct = default)
        => await Set.Include(po => po.Supplier)
                    .Include(po => po.Items)
                        .ThenInclude(i => i.Medicine)
                    .FirstOrDefaultAsync(po => po.Id == id, ct);

    public Task<bool> HasActivePurchaseOrderForMedicineAsync(int medicineId, CancellationToken ct = default)
    {
        var activeStatuses = new[]
        {
            PurchaseOrderStatus.Draft,
            PurchaseOrderStatus.PendingApproval,
            PurchaseOrderStatus.Approved,
            PurchaseOrderStatus.Ordered,
            PurchaseOrderStatus.PartiallyReceived
        };

        return Set.AnyAsync(
            po => activeStatuses.Contains(po.Status) && po.Items.Any(i => i.MedicineId == medicineId),
            ct);
    }
}

public sealed class SaleRepository : Repository<Sale>, ISaleRepository
{
    public SaleRepository(PharmaStockDbContext context) : base(context) { }

    public async Task<IReadOnlyList<Sale>> GetRecentWithDetailsAsync(int count = 50, CancellationToken ct = default)
        => await Set.AsNoTracking()
            .Include(s => s.Items)
                .ThenInclude(i => i.Medicine)
            .Include(s => s.Items)
                .ThenInclude(i => i.Batch)
            .OrderByDescending(s => s.SaleDateUtc)
            .Take(count)
            .ToListAsync(ct);

    public async Task<decimal> GetTotalSalesAmountAsync(CancellationToken ct = default)
        => await Set.Where(s => s.Status == SaleStatus.Completed)
                    .SumAsync(s => (decimal?)s.TotalAmount, ct) ?? 0m;
}
