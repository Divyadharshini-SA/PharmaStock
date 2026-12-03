using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PharmaStock.MVC.Models.Entities;
using PharmaStock.Shared.Constants;

namespace PharmaStock.MVC.Data;

/// <summary>
/// Idempotent startup seeder for Identity roles and sample pharmacy catalog/batches.
/// Gracefully handles environments where SQL Server / LocalDB is not yet installed.
/// </summary>
public static class DbSeeder
{
    public static async Task<(bool Connected, string StatusMessage)> TrySeedAsync(
        IServiceProvider services,
        IConfiguration configuration,
        ILogger logger)
    {
        try
        {
            using var scope = services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<PharmaStockDbContext>();

            if (!await db.Database.CanConnectAsync())
            {
                const string msg = "MySQL 8.0 (127.0.0.1:3306, schema 'pharmastock') is not reachable or credentials are not set. Set MySql:User and MySql:Password via 'dotnet user-secrets' and run 'dotnet dotnet-ef database update --project src/PharmaStock.MVC'.";
                logger.LogWarning(msg);
                return (false, msg);
            }

            if ((await db.Database.GetPendingMigrationsAsync()).Any())
            {
                await db.Database.MigrateAsync();
            }

            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            foreach (var role in Roles.All)
            {
                if (!await roleManager.RoleExistsAsync(role))
                {
                    await roleManager.CreateAsync(new IdentityRole(role));
                }
            }

            // Optional user seeding ONLY if password is supplied via User Secrets or Environment Variable
            var adminSeedPwd = configuration["SeedUsers:AdminPassword"];
            if (!string.IsNullOrWhiteSpace(adminSeedPwd))
            {
                var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
                var adminEmail = configuration["SeedUsers:AdminEmail"] ?? "admin@pharmastock.local";
                if (await userManager.FindByEmailAsync(adminEmail) is null)
                {
                    var admin = new ApplicationUser
                    {
                        UserName = adminEmail,
                        Email = adminEmail,
                        FullName = "System Administrator",
                        EmailConfirmed = true
                    };
                    var res = await userManager.CreateAsync(admin, adminSeedPwd);
                    if (res.Succeeded)
                    {
                        await userManager.AddToRoleAsync(admin, Roles.Admin);
                    }
                }
            }

            if (!await db.Categories.AnyAsync())
            {
                var antibiotics = new Category { Name = "Antibiotics", Description = "Bacterial infection treatments" };
                var analgesics = new Category { Name = "Analgesics", Description = "Pain relief and antipyretics" };
                var cardiovascular = new Category { Name = "Cardiovascular", Description = "Hypertension and cardiac care" };
                var endocrine = new Category { Name = "Endocrine", Description = "Diabetes and hormone therapy" };
                db.Categories.AddRange(antibiotics, analgesics, cardiovascular, endocrine);
                await db.SaveChangesAsync();

                var sup1 = new Supplier
                {
                    Name = "MedCore Pharmaceuticals Ltd",
                    ContactPerson = "Dr. Priya Nair",
                    Email = "orders@medcore.example.com",
                    Phone = "+1-555-0101",
                    Address = "100 BioPark Ave",
                    LeadTimeDays = 3
                };
                var sup2 = new Supplier
                {
                    Name = "GlobalHealth Distributors",
                    ContactPerson = "Marcus Chen",
                    Email = "supply@globalhealth.example.com",
                    Phone = "+1-555-0202",
                    Address = "450 Logistics Way",
                    LeadTimeDays = 5
                };
                db.Suppliers.AddRange(sup1, sup2);
                await db.SaveChangesAsync();

                var m1 = new Medicine
                {
                    Name = "Amoxicillin 500mg Capsules",
                    GenericName = "Amoxicillin",
                    Sku = "MED-AMX-500",
                    CategoryId = antibiotics.Id,
                    ReorderLevel = 40,
                    TargetStockLevel = 200,
                    UnitPrice = 12.50m,
                    Description = "Broad-spectrum penicillin antibiotic"
                };
                var m2 = new Medicine
                {
                    Name = "Paracetamol 500mg Tablets",
                    GenericName = "Acetaminophen",
                    Sku = "MED-PCM-500",
                    CategoryId = analgesics.Id,
                    ReorderLevel = 50,
                    TargetStockLevel = 250,
                    UnitPrice = 4.20m,
                    Description = "Analgesic and antipyretic"
                };
                var m3 = new Medicine
                {
                    Name = "Atorvastatin 20mg Tablets",
                    GenericName = "Atorvastatin Calcium",
                    Sku = "MED-ATV-020",
                    CategoryId = cardiovascular.Id,
                    ReorderLevel = 30,
                    TargetStockLevel = 150,
                    UnitPrice = 18.75m,
                    Description = "Lipid-lowering statin"
                };
                var m4 = new Medicine
                {
                    Name = "Metformin 850mg Tablets",
                    GenericName = "Metformin Hydrochloride",
                    Sku = "MED-MET-850",
                    CategoryId = endocrine.Id,
                    ReorderLevel = 35,
                    TargetStockLevel = 180,
                    UnitPrice = 9.40m,
                    Description = "First-line type 2 diabetes therapy"
                };
                db.Medicines.AddRange(m1, m2, m3, m4);
                await db.SaveChangesAsync();

                db.MedicineSuppliers.AddRange(
                    new MedicineSupplier { MedicineId = m1.Id, SupplierId = sup1.Id, UnitSupplyPrice = 8.50m, IsPreferred = true },
                    new MedicineSupplier { MedicineId = m2.Id, SupplierId = sup2.Id, UnitSupplyPrice = 2.40m, IsPreferred = true },
                    new MedicineSupplier { MedicineId = m3.Id, SupplierId = sup1.Id, UnitSupplyPrice = 12.00m, IsPreferred = true },
                    new MedicineSupplier { MedicineId = m4.Id, SupplierId = sup2.Id, UnitSupplyPrice = 5.80m, IsPreferred = true }
                );

                var today = DateOnly.FromDateTime(DateTime.UtcNow);
                db.Batches.AddRange(
                    new Batch
                    {
                        MedicineId = m1.Id, SupplierId = sup1.Id, BatchNumber = "AMX-2026-01",
                        ManufacturingDate = today.AddMonths(-11), ExpiryDate = today.AddDays(5),
                        PurchasePrice = 8.50m, SellingPrice = 12.50m, InitialQuantity = 30, AvailableQuantity = 18
                    },
                    new Batch
                    {
                        MedicineId = m1.Id, SupplierId = sup1.Id, BatchNumber = "AMX-2026-02",
                        ManufacturingDate = today.AddMonths(-2), ExpiryDate = today.AddMonths(14),
                        PurchasePrice = 8.50m, SellingPrice = 12.50m, InitialQuantity = 100, AvailableQuantity = 90
                    },
                    new Batch
                    {
                        MedicineId = m2.Id, SupplierId = sup2.Id, BatchNumber = "PCM-2026-01",
                        ManufacturingDate = today.AddMonths(-10), ExpiryDate = today.AddDays(18),
                        PurchasePrice = 2.40m, SellingPrice = 4.20m, InitialQuantity = 40, AvailableQuantity = 25
                    },
                    new Batch
                    {
                        MedicineId = m3.Id, SupplierId = sup1.Id, BatchNumber = "ATV-2025-99",
                        ManufacturingDate = today.AddMonths(-18), ExpiryDate = today.AddDays(-3),
                        PurchasePrice = 12.00m, SellingPrice = 18.75m, InitialQuantity = 15, AvailableQuantity = 10
                    },
                    new Batch
                    {
                        MedicineId = m4.Id, SupplierId = sup2.Id, BatchNumber = "MET-2026-07",
                        ManufacturingDate = today.AddMonths(-4), ExpiryDate = today.AddDays(45),
                        PurchasePrice = 5.80m, SellingPrice = 9.40m, InitialQuantity = 20, AvailableQuantity = 20
                    }
                );

                await db.SaveChangesAsync();
            }

            return (true, "Connected to MySQL 8.0 and seeded successfully.");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Database initialization skipped because MySQL is unavailable or credentials were not provided.");
            return (false, $"MySQL unavailable ({ex.Message}). Configure MySql:User & MySql:Password via User Secrets and apply EF Core migrations.");
        }
    }
}
