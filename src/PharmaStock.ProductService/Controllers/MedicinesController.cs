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
[Authorize(Roles = $"{Roles.Admin},{Roles.Pharmacist}")]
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
    public async Task<IActionResult> Search(
        [FromQuery] string? q, [FromQuery] int? categoryId, CancellationToken ct)
    {
        bool canUseCache = !categoryId.HasValue;
        var cacheKey = CacheKeys.MedicineSearch(q ?? "all");

        if (canUseCache)
        {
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
                _logger.LogWarning(ex, "Cache unavailable; falling back to ProductDB.");
            }
        }

        var query = _db.Medicines.AsNoTracking().Include(m => m.Category).AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(m => m.Name.Contains(term) || m.GenericName.Contains(term) || m.Sku.Contains(term));
        }

        if (categoryId.HasValue && categoryId.Value > 0)
        {
            query = query.Where(m => m.CategoryId == categoryId.Value);
        }

        var items = await query.OrderBy(m => m.Name)
            .Select(m => new MedicineDto(
                m.Id, m.Name, m.GenericName, m.Sku, m.CategoryId,
                m.Category != null ? m.Category.Name : "General",
                m.ReorderLevel, m.TargetStockLevel, m.UnitPrice, 0,
                m.IsActive, m.CreatedAtUtc, m.UpdatedAtUtc))
            .ToListAsync(ct);

        var json = JsonSerializer.Serialize(items);
        if (canUseCache)
        {
            try
            {
                await _cache.SetStringAsync(cacheKey, json, new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(1)
                }, ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not write medicine search results to cache.");
            }
        }

        return Content(json, "application/json");
    }

    [HttpGet("{id:int:min(1)}")]
    public async Task<IActionResult> GetById(int id, CancellationToken ct)
    {
        var med = await _db.Medicines.AsNoTracking().Include(m => m.Category)
            .FirstOrDefaultAsync(m => m.Id == id, ct);
        if (med is null)
        {
            return NotFound();
        }

        return Ok(new MedicineDetailDto(
            med.Id, med.Name, med.GenericName, med.Sku, med.CategoryId,
            med.Category?.Name ?? "General", med.ReorderLevel, med.TargetStockLevel,
            med.UnitPrice, med.Description, med.IsActive, med.CreatedAtUtc, med.UpdatedAtUtc));
    }

    [HttpGet("check-sku")]
    public async Task<IActionResult> CheckSku([FromQuery] string sku, [FromQuery] int? excludeId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(sku))
        {
            return Ok(new { unique = true });
        }

        var norm = sku.Trim();
        bool exists = await _db.Medicines.AnyAsync(
            m => m.Sku == norm && (!excludeId.HasValue || m.Id != excludeId.Value), ct);
        return Ok(new { unique = !exists });
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateMedicineRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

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
            UnitPrice = request.UnitPrice,
            Description = request.Description?.Trim()
        };

        _db.Medicines.Add(entity);
        await _db.SaveChangesAsync(ct);
        await InvalidateAllCacheAsync(ct);

        return CreatedAtAction(nameof(GetById), new { id = entity.Id }, entity);
    }

    [HttpPut("{id:int:min(1)}")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateMedicineRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var med = await _db.Medicines.FirstOrDefaultAsync(m => m.Id == id, ct);
        if (med is null)
        {
            return NotFound();
        }

        var normSku = request.Sku.Trim();
        if (await _db.Medicines.AnyAsync(m => m.Sku == normSku && m.Id != id, ct))
        {
            return Conflict(new { message = $"SKU '{normSku}' already exists." });
        }

        med.Name = request.Name.Trim();
        med.GenericName = request.GenericName.Trim();
        med.Sku = normSku;
        med.CategoryId = request.CategoryId;
        med.ReorderLevel = request.ReorderLevel;
        med.TargetStockLevel = request.TargetStockLevel;
        med.UnitPrice = request.UnitPrice;
        med.Description = request.Description?.Trim();
        med.IsActive = request.IsActive;
        med.UpdatedAtUtc = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);
        await InvalidateAllCacheAsync(ct);

        return Ok(new MedicineDetailDto(
            med.Id, med.Name, med.GenericName, med.Sku, med.CategoryId,
            "", med.ReorderLevel, med.TargetStockLevel, med.UnitPrice,
            med.Description, med.IsActive, med.CreatedAtUtc, med.UpdatedAtUtc));
    }

    [HttpDelete("{id:int:min(1)}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var med = await _db.Medicines.FirstOrDefaultAsync(m => m.Id == id, ct);
        if (med is null)
        {
            return NotFound();
        }

        _db.Medicines.Remove(med);
        await _db.SaveChangesAsync(ct);
        await InvalidateAllCacheAsync(ct);
        return NoContent();
    }

    private async Task InvalidateAllCacheAsync(CancellationToken ct)
    {
        try
        {
            await _cache.RemoveAsync(CacheKeys.MedicineSearch("all"), ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not invalidate search cache.");
        }
    }
}

[ApiController]
[Route("api/categories")]
[Authorize(Roles = $"{Roles.Admin},{Roles.Pharmacist}")]
public sealed class CategoriesController : ControllerBase
{
    private readonly ProductDbContext _db;
    public CategoriesController(ProductDbContext db) => _db = db;

    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken ct)
        => Ok(await _db.Categories.AsNoTracking().OrderBy(c => c.Name)
            .Select(c => new CategoryDto(c.Id, c.Name, c.Description)).ToListAsync(ct));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateCategoryRequest req, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var name = req.Name.Trim();
        if (await _db.Categories.AnyAsync(c => c.Name == name, ct))
        {
            return Conflict(new { message = $"Category '{name}' already exists." });
        }

        var cat = new CategoryEntity { Name = name, Description = req.Description?.Trim() };
        _db.Categories.Add(cat);
        await _db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(GetAll), new { id = cat.Id }, new CategoryDto(cat.Id, cat.Name, cat.Description));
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
        => Ok(await _db.Suppliers.AsNoTracking().OrderBy(s => s.Name)
            .Select(s => new SupplierDto(s.Id, s.Name, s.ContactPerson, s.Email, s.Phone, s.Address, s.LeadTimeDays, s.IsActive))
            .ToListAsync(ct));

    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Create([FromBody] CreateSupplierRequest req, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var email = req.Email.Trim();
        if (await _db.Suppliers.AnyAsync(s => s.Email == email, ct))
        {
            return Conflict(new { message = $"Supplier with email '{email}' already exists." });
        }

        var s = new SupplierEntity
        {
            Name = req.Name.Trim(),
            ContactPerson = req.ContactPerson.Trim(),
            Email = email,
            Phone = req.Phone.Trim(),
            Address = req.Address?.Trim() ?? string.Empty,
            LeadTimeDays = req.LeadTimeDays,
            IsActive = true
        };
        _db.Suppliers.Add(s);
        await _db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(GetAll), new { id = s.Id },
            new SupplierDto(s.Id, s.Name, s.ContactPerson, s.Email, s.Phone, s.Address, s.LeadTimeDays, s.IsActive));
    }
}
