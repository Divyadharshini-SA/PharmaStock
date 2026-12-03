using PharmaStock.MVC.Models.Entities;

namespace PharmaStock.MVC.Repositories;

public interface IUnitOfWork
{
    Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken ct = default);
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}

public interface IMedicineRepository : IRepository<Medicine>
{
    Task<IReadOnlyList<Medicine>> SearchWithDetailsAsync(string? query, int? categoryId, CancellationToken ct = default);
    Task<Medicine?> GetByIdWithDetailsAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<Medicine>> GetAllWithBatchesAndSuppliersAsync(CancellationToken ct = default);
}

public interface IBatchRepository : IRepository<Batch>
{
    Task<IReadOnlyList<Batch>> GetAllWithDetailsAsync(int? medicineId = null, CancellationToken ct = default);
    Task<IReadOnlyList<Batch>> GetEligibleBatchesForMedicineAsync(int medicineId, DateOnly asOfDate, CancellationToken ct = default);
    Task<IReadOnlyList<Batch>> GetBatchesExpiringUpToAsync(DateOnly maxDateInclusive, CancellationToken ct = default);
    Task<bool> BatchExistsAsync(int medicineId, string batchNumber, CancellationToken ct = default);
}

public interface IPurchaseOrderRepository : IRepository<PurchaseOrder>
{
    Task<IReadOnlyList<PurchaseOrder>> GetAllWithDetailsAsync(int? supplierId = null, CancellationToken ct = default);
    Task<PurchaseOrder?> GetByIdWithItemsAsync(int id, CancellationToken ct = default);
    Task<bool> HasActivePurchaseOrderForMedicineAsync(int medicineId, CancellationToken ct = default);
}

public interface ISaleRepository : IRepository<Sale>
{
    Task<IReadOnlyList<Sale>> GetRecentWithDetailsAsync(int count = 50, CancellationToken ct = default);
    Task<decimal> GetTotalSalesAmountAsync(CancellationToken ct = default);
}
