using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace PharmaStock.ProductService.Data;

public class CategoryEntity
{
    public int Id { get; set; }
    [Required, StringLength(100)]
    public string Name { get; set; } = string.Empty;
    [StringLength(300)]
    public string? Description { get; set; }
}

public class MedicineEntity
{
    public int Id { get; set; }
    [Required, StringLength(150)]
    public string Name { get; set; } = string.Empty;
    [Required, StringLength(150)]
    public string GenericName { get; set; } = string.Empty;
    [Required, StringLength(40)]
    public string Sku { get; set; } = string.Empty;
    public int CategoryId { get; set; }
    public CategoryEntity? Category { get; set; }
    public int ReorderLevel { get; set; } = 20;
    public int TargetStockLevel { get; set; } = 100;
    [Column(TypeName = "decimal(18,2)")]
    public decimal UnitPrice { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class SupplierEntity
{
    public int Id { get; set; }
    [Required, StringLength(150)]
    public string Name { get; set; } = string.Empty;
    [Required, StringLength(100)]
    public string ContactPerson { get; set; } = string.Empty;
    [Required, EmailAddress, StringLength(150)]
    public string Email { get; set; } = string.Empty;
    [StringLength(30)]
    public string Phone { get; set; } = string.Empty;
    public int LeadTimeDays { get; set; } = 5;
    public bool IsActive { get; set; } = true;
}

public class ProductDbContext : DbContext
{
    public ProductDbContext(DbContextOptions<ProductDbContext> options) : base(options) { }

    public DbSet<CategoryEntity> Categories => Set<CategoryEntity>();
    public DbSet<MedicineEntity> Medicines => Set<MedicineEntity>();
    public DbSet<SupplierEntity> Suppliers => Set<SupplierEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<MedicineEntity>(e =>
        {
            e.HasIndex(m => m.Sku).IsUnique();
            e.HasIndex(m => m.Name);
            e.Property(m => m.UnitPrice).HasPrecision(18, 2);
        });
    }
}
