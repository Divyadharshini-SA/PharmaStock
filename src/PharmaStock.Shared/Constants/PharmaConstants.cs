namespace PharmaStock.Shared.Constants;

/// <summary>
/// System-wide role names used across ASP.NET Core Identity, JWT claims, Ocelot routes, and MCP RBAC.
/// </summary>
public static class Roles
{
    public const string Admin = "Admin";
    public const string Pharmacist = "Pharmacist";
    public const string Supplier = "Supplier";

    public const string SupplierIdClaim = "supplier_id";

    public static readonly string[] All = [Admin, Pharmacist, Supplier];
}

/// <summary>
/// Authorization policy names used in MVC and Web APIs.
/// </summary>
public static class Policies
{
    public const string RequireAdmin = "RequireAdmin";
    public const string RequireStaff = "RequireStaff";
    public const string RequireSupplierOrAdmin = "RequireSupplierOrAdmin";
    public const string CanManageInventory = "CanManageInventory";
    public const string CanProcessSales = "CanProcessSales";
}

/// <summary>
/// Redis cache key templates and TTL defaults.
/// </summary>
public static class CacheKeys
{
    public const string MedicineSearchPrefix = "pharmastock:medicines:search:";
    public static string MedicineSearch(string query) => $"{MedicineSearchPrefix}{query.Trim().ToLowerInvariant()}";
}

/// <summary>
/// Azure App Configuration feature flags.
/// </summary>
public static class FeatureFlags
{
    public const string SupplierAutoOrdering = "SupplierAutoOrdering";
}
