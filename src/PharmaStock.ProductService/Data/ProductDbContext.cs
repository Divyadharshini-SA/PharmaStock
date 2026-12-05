using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;
using MySql.Data.MySqlClient;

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
    [StringLength(500)]
    public string? Description { get; set; }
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
    [StringLength(300)]
    public string Address { get; set; } = string.Empty;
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
        modelBuilder.Entity<CategoryEntity>(e =>
        {
            e.HasIndex(c => c.Name).IsUnique();
        });
        modelBuilder.Entity<MedicineEntity>(e =>
        {
            e.HasIndex(m => m.Sku).IsUnique();
            e.HasIndex(m => m.Name);
            e.Property(m => m.UnitPrice).HasPrecision(18, 2);
        });
        modelBuilder.Entity<SupplierEntity>(e =>
        {
            e.HasIndex(s => s.Email).IsUnique();
        });
    }
}

public static class ProductDbInitializer
{
    public static async Task EnsureCreatedAndSeedAsync(
        IServiceProvider services, string connectionString, ILogger logger)
    {
        try
        {
            var csb = new MySqlConnectionStringBuilder(connectionString);
            var dbName = csb.Database;
            if (!string.IsNullOrWhiteSpace(dbName))
            {
                csb.Database = string.Empty;
                await using var conn = new MySqlConnection(csb.ConnectionString);
                await conn.OpenAsync();
                await using var cmd = conn.CreateCommand();
                cmd.CommandText = $"CREATE DATABASE IF NOT EXISTS `{dbName.Replace("`", "")}` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;";
                await cmd.ExecuteNonQueryAsync();
            }

            using var scope = services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ProductDbContext>();
            await db.Database.EnsureCreatedAsync();

            var categoriesToSeed = new[]
            {
                ("Antibiotics", "Bacterial infection treatments"),
                ("Analgesics", "Pain relief and antipyretics"),
                ("Cardiovascular", "Hypertension and cardiac care"),
                ("Endocrine", "Diabetes and hormone therapy"),
                ("Respiratory", "Inhalers, bronchodilators, and asthma care"),
                ("Gastrointestinal", "Antacids and proton-pump inhibitors"),
                ("Dermatology", "Topical creams, antifungals, and skin treatments"),
                ("Vitamins & Supplements", "Essential vitamins, minerals, and nutritional support"),
                ("Antivirals", "Antiviral therapies and infection control"),
                ("Ophthalmology", "Sterile eye drops and ocular care")
            };

            foreach (var (name, desc) in categoriesToSeed)
            {
                if (!await db.Categories.AnyAsync(c => c.Name == name))
                {
                    db.Categories.Add(new CategoryEntity { Name = name, Description = desc });
                }
            }
            await db.SaveChangesAsync();

            var suppliersToSeed = new[]
            {
                new SupplierEntity { Name = "MedCore Pharmaceuticals Ltd", ContactPerson = "Dr. Priya Nair", Email = "orders@medcore.example.com", Phone = "+1-555-0101", Address = "100 BioPark Ave", LeadTimeDays = 3 },
                new SupplierEntity { Name = "GlobalHealth Distributors", ContactPerson = "Marcus Chen", Email = "supply@globalhealth.example.com", Phone = "+1-555-0202", Address = "450 Logistics Way", LeadTimeDays = 5 },
                new SupplierEntity { Name = "Apex BioSupply", ContactPerson = "Elena Rostova", Email = "orders@apexbiosupply.example.com", Phone = "+1-555-0303", Address = "780 Pharma Hub Blvd", LeadTimeDays = 4 },
                new SupplierEntity { Name = "NovaMed Logistics", ContactPerson = "Tariq Mahmood", Email = "dispatch@novamed.example.com", Phone = "+1-555-0404", Address = "220 Harbor Industrial Rd", LeadTimeDays = 2 },
                new SupplierEntity { Name = "Vanguard Pharma Corp", ContactPerson = "Dr. Ananya Rao", Email = "procurement@vanguardpharma.example.com", Phone = "+1-555-0505", Address = "890 Meridian Science Park", LeadTimeDays = 4 },
                new SupplierEntity { Name = "Zenith Clinical Supply", ContactPerson = "Liam O'Connor", Email = "orders@zenithclinical.example.com", Phone = "+1-555-0606", Address = "310 Northgate Commerce Dr", LeadTimeDays = 6 }
            };

            foreach (var sup in suppliersToSeed)
            {
                if (!await db.Suppliers.AnyAsync(s => s.Email == sup.Email))
                {
                    db.Suppliers.Add(sup);
                }
            }
            await db.SaveChangesAsync();

            var catMap = await db.Categories.ToDictionaryAsync(c => c.Name, c => c.Id);

            var medicinesToSeed = new[]
            {
                ("Amoxicillin 500mg Capsules", "Amoxicillin", "MED-AMX-500", "Antibiotics", 40, 200, 12.50m, "Broad-spectrum penicillin antibiotic"),
                ("Paracetamol 500mg Tablets", "Acetaminophen", "MED-PCM-500", "Analgesics", 50, 250, 4.20m, "Analgesic and antipyretic"),
                ("Atorvastatin 20mg Tablets", "Atorvastatin Calcium", "MED-ATV-020", "Cardiovascular", 30, 150, 18.75m, "Lipid-lowering statin"),
                ("Metformin 850mg Tablets", "Metformin Hydrochloride", "MED-MET-850", "Endocrine", 35, 180, 9.40m, "First-line type 2 diabetes therapy"),
                ("Azithromycin 250mg Tablets", "Azithromycin", "MED-AZM-250", "Antibiotics", 30, 120, 15.00m, "Macrolide antibiotic pack"),
                ("Omeprazole 20mg Capsules", "Omeprazole", "MED-OMP-020", "Gastrointestinal", 25, 150, 8.50m, "Proton pump inhibitor"),
                ("Salbutamol 100mcg Inhaler", "Albuterol", "MED-SAL-100", "Respiratory", 15, 80, 22.00m, "Metered-dose rescue inhaler"),
                ("Cetirizine 10mg Tablets", "Cetirizine Hydrochloride", "MED-CTZ-010", "Respiratory", 25, 150, 3.80m, "Non-drowsy antihistamine"),
                ("Losartan 50mg Tablets", "Losartan Potassium", "MED-LOS-050", "Cardiovascular", 30, 140, 11.20m, "ARB antihypertensive"),
                ("Ciprofloxacin 500mg Tablets", "Ciprofloxacin", "MED-CIP-500", "Antibiotics", 35, 160, 14.80m, "Fluoroquinolone antibiotic for urinary and respiratory infections"),
                ("Ibuprofen 400mg Tablets", "Ibuprofen", "MED-IBU-400", "Analgesics", 60, 300, 5.60m, "NSAID anti-inflammatory and pain reliever"),
                ("Amlodipine 5mg Tablets", "Amlodipine Besylate", "MED-AML-005", "Cardiovascular", 40, 180, 9.90m, "Calcium channel blocker for blood pressure control"),
                ("Insulin Glargine 100U/mL Pen", "Insulin Glargine", "MED-INS-100", "Endocrine", 20, 90, 48.50m, "Long-acting basal insulin prefilled pen"),
                ("Pantoprazole 40mg Tablets", "Pantoprazole Sodium", "MED-PAN-040", "Gastrointestinal", 30, 150, 10.25m, "Delayed-release acid reflux treatment"),
                ("Montelukast 10mg Tablets", "Montelukast Sodium", "MED-MNT-010", "Respiratory", 25, 120, 13.40m, "Leukotriene receptor antagonist for asthma maintenance"),
                ("Hydrocortisone 1% Cream 30g", "Hydrocortisone", "MED-HYD-001", "Dermatology", 20, 100, 7.90m, "Topical corticosteroid for skin inflammation"),
                ("Vitamin D3 2000 IU Softgels", "Cholecalciferol", "MED-VTD-002", "Vitamins & Supplements", 45, 220, 11.00m, "Daily bone and immune support supplement"),
                ("Oseltamivir 75mg Capsules", "Oseltamivir Phosphate", "MED-OSL-075", "Antivirals", 20, 100, 34.00m, "Neuraminidase inhibitor for influenza treatment"),
                ("Moxifloxacin 0.5% Eye Drops", "Moxifloxacin", "MED-MOX-005", "Ophthalmology", 15, 75, 24.50m, "Sterile ophthalmic solution for bacterial conjunctivitis")
            };

            foreach (var (name, generic, sku, catName, reorder, target, price, desc) in medicinesToSeed)
            {
                if (!await db.Medicines.AnyAsync(m => m.Sku == sku))
                {
                    db.Medicines.Add(new MedicineEntity
                    {
                        Name = name,
                        GenericName = generic,
                        Sku = sku,
                        CategoryId = catMap[catName],
                        ReorderLevel = reorder,
                        TargetStockLevel = target,
                        UnitPrice = price,
                        Description = desc,
                        IsActive = true
                    });
                }
            }
            await db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "ProductService database initialization skipped or failed.");
        }
    }
}
