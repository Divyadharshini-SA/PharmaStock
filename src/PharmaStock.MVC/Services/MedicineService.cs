using PharmaStock.MVC.Models.Entities;
using PharmaStock.MVC.Repositories;
using PharmaStock.Shared.DTOs;
using PharmaStock.Shared.Exceptions;
using PharmaStock.Shared.Utilities;

namespace PharmaStock.MVC.Services;

public interface IMedicineService
{
    Task<IReadOnlyList<MedicineDto>> SearchAsync(string? query, int? categoryId, CancellationToken ct = default);
    Task<Medicine?> GetDetailsAsync(int id, CancellationToken ct = default);
    Task<Medicine> CreateAsync(Medicine medicine, CancellationToken ct = default);
    Task UpdateAsync(Medicine medicine, CancellationToken ct = default);
    Task<bool> IsSkuUniqueAsync(string sku, int? excludeId = null, CancellationToken ct = default);
    Task<string> ExportCsvAsync(CancellationToken ct = default);
    Task<int> ImportCsvAsync(string csvContent, int defaultCategoryId, CancellationToken ct = default);
}

public sealed class MedicineService : IMedicineService
{
    private readonly IMedicineRepository _medicineRepo;
    private readonly IRepository<Category> _categoryRepo;

    public MedicineService(IMedicineRepository medicineRepo, IRepository<Category> categoryRepo)
    {
        _medicineRepo = medicineRepo;
        _categoryRepo = categoryRepo;
    }

    public async Task<IReadOnlyList<MedicineDto>> SearchAsync(
        string? query, int? categoryId, CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var items = await _medicineRepo.SearchWithDetailsAsync(query, categoryId, ct);

        return items.Select(m => new MedicineDto(
            m.Id,
            m.Name,
            m.GenericName,
            m.Sku,
            m.CategoryId,
            m.Category?.Name ?? "Uncategorized",
            m.ReorderLevel,
            m.TargetStockLevel,
            m.UnitPrice,
            m.Batches.Where(b => b.ExpiryDate > today && b.AvailableQuantity > 0).Sum(b => b.AvailableQuantity),
            m.IsActive,
            m.CreatedAtUtc,
            m.UpdatedAtUtc)).ToList();
    }

    public Task<Medicine?> GetDetailsAsync(int id, CancellationToken ct = default)
        => _medicineRepo.GetByIdWithDetailsAsync(id, ct);

    public async Task<Medicine> CreateAsync(Medicine medicine, CancellationToken ct = default)
    {
        if (!await IsSkuUniqueAsync(medicine.Sku, null, ct))
        {
            throw new PharmaStockException($"SKU '{medicine.Sku}' is already in use.", "DUPLICATE_SKU");
        }

        await _medicineRepo.AddAsync(medicine, ct);
        await _medicineRepo.SaveChangesAsync(ct);
        return medicine;
    }

    public async Task UpdateAsync(Medicine medicine, CancellationToken ct = default)
    {
        if (!await IsSkuUniqueAsync(medicine.Sku, medicine.Id, ct))
        {
            throw new PharmaStockException($"SKU '{medicine.Sku}' is already in use.", "DUPLICATE_SKU");
        }

        _medicineRepo.Update(medicine);
        await _medicineRepo.SaveChangesAsync(ct);
    }

    public async Task<bool> IsSkuUniqueAsync(string sku, int? excludeId = null, CancellationToken ct = default)
    {
        var normalized = sku.Trim();
        var matches = await _medicineRepo.FindAsync(m => m.Sku == normalized, ct);
        return !matches.Any(m => excludeId is null || m.Id != excludeId.Value);
    }

    public async Task<string> ExportCsvAsync(CancellationToken ct = default)
    {
        var data = await SearchAsync(null, null, ct);
        return CsvSerializer.Export(data);
    }

    public async Task<int> ImportCsvAsync(string csvContent, int defaultCategoryId, CancellationToken ct = default)
    {
        var rows = CsvSerializer.ParseWithHeaders(csvContent);
        if (rows.Count == 0)
        {
            return 0;
        }

        var categories = await _categoryRepo.GetAllAsync(ct);
        int fallbackCat = categories.FirstOrDefault(c => c.Id == defaultCategoryId)?.Id
                          ?? categories.FirstOrDefault()?.Id
                          ?? throw new PharmaStockException("Create at least one category before importing medicines.");

        int imported = 0;
        foreach (var row in rows)
        {
            if (!row.TryGetValue("Sku", out var sku) || string.IsNullOrWhiteSpace(sku))
            {
                continue;
            }

            if (!await IsSkuUniqueAsync(sku, null, ct))
            {
                continue;
            }

            var med = new Medicine
            {
                Name = row.GetValueOrDefault("Name", sku),
                GenericName = row.GetValueOrDefault("GenericName", row.GetValueOrDefault("Name", sku)),
                Sku = sku.Trim(),
                CategoryId = fallbackCat,
                ReorderLevel = int.TryParse(row.GetValueOrDefault("ReorderLevel"), out var rl) ? rl : 20,
                TargetStockLevel = int.TryParse(row.GetValueOrDefault("TargetStockLevel"), out var ts) ? ts : 100,
                UnitPrice = decimal.TryParse(row.GetValueOrDefault("UnitPrice"), out var up) && up > 0 ? up : 1.00m,
                Description = row.GetValueOrDefault("Description"),
                IsActive = true
            };

            await _medicineRepo.AddAsync(med, ct);
            imported++;
        }

        if (imported > 0)
        {
            await _medicineRepo.SaveChangesAsync(ct);
        }

        return imported;
    }
}
