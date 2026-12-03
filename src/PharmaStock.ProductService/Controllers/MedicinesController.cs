using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using PharmaStock.ProductService.Data;
using PharmaStock.Shared.Constants;
using PharmaStock.Shared.DTOs;

namespace PharmaStock.ProductService.Controllers;

[ApiController]
[Route("api/medicines")]
[Authorize]
public sealed class MedicinesController : ControllerBase
{
    private readonly ProductDbContext _db;
    private readonly IDistributedCache _cache;
    private readonly ILogger<MedicinesController> _logger;

    public MedicinesController(
        ProductDbContext db,
        IDistributedCache cache,
        ILogger<MedicinesController> logger)
    {
        _db = db;
        _cache = cache;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> Search([FromQuery] string? q, CancellationToken ct)
    {
        var cacheKey = CacheKeys.MedicineSearch(q ?? "all");

        try
        {
            var cached = await _cache.GetStringAsync(cacheKey, ct);
            if (!string.IsNullOrEmpty(cached))
            {
                return Content(cached, "application/json");
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Redis unavailable; falling back to ProductDB.");
        }

        var query = _db.Medicines.AsNoTracking().Include(m => m.Category).AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(m => m.Name.Contains(term) || m.GenericName.Contains(term) || m.Sku.Contains(term));
        }

        var items = await query.OrderBy(m => m.Name)
            .Select(m => new MedicineDto(
                m.Id, m.Name, m.GenericName, m.Sku, m.CategoryId,
                m.Category != null ? m.Category.Name : "General",
                m.ReorderLevel, m.TargetStockLevel, m.UnitPrice, 0,
                m.IsActive, m.CreatedAtUtc, m.UpdatedAtUtc))
            .ToListAsync(ct);

        var json = JsonSerializer.Serialize(items);
        try
        {
            await _cache.SetStringAsync(cacheKey, json, new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(2)
            }, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not write medicine search results to Redis.");
        }

        return Content(json, "application/json");
    }

    [HttpGet("{id:int:min(1)}")]
    public async Task<IActionResult> GetById(int id, CancellationToken ct)
    {
        var med = await _db.Medicines.AsNoTracking().Include(m => m.Category).FirstOrDefaultAsync(m => m.Id == id, ct);
        return med is null ? NotFound() : Ok(med);
    }

    [HttpPost]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Pharmacist}")]
    public async Task<IActionResult> Create([FromBody] CreateMedicineRequest request, CancellationToken ct)
    {
        if (await _db.Medicines.AnyAsync(m => m.Sku == request.Sku.Trim(), ct))
        {
            return Conflict(new { message = $"SKU '{request.Sku}' already exists." });
        }

        var entity = new MedicineEntity
        {
            Name = request.Name.Trim(),
            GenericName = request.GenericName.Trim(),
            Sku = request.Sku.Trim(),
            CategoryId = request.CategoryId,
            ReorderLevel = request.ReorderLevel,
            TargetStockLevel = request.TargetStockLevel,
            UnitPrice = request.UnitPrice
        };

        _db.Medicines.Add(entity);
        await _db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(GetById), new { id = entity.Id }, entity);
    }
}

[ApiController]
[Route("api/suppliers")]
[Authorize(Roles = $"{Roles.Admin},{Roles.Pharmacist}")]
public sealed class SuppliersController : ControllerBase
{
    private readonly ProductDbContext _db;
    public SuppliersController(ProductDbContext db) => _db = db;

    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken ct)
        => Ok(await _db.Suppliers.AsNoTracking().OrderBy(s => s.Name).ToListAsync(ct));
}
