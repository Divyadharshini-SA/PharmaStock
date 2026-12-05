using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using PharmaStock.Shared.DTOs;
using PharmaStock.Shared.Enums;
using PharmaStock.Shared.Exceptions;

namespace PharmaStock.MVC.Services.Gateway;

public interface IPharmaGatewayClient
{
    // ProductService via Ocelot
    Task<IReadOnlyList<MedicineDto>> GetMedicinesAsync(string? query = null, int? categoryId = null, CancellationToken ct = default);
    Task<MedicineDetailDto?> GetMedicineByIdAsync(int id, CancellationToken ct = default);
    Task<bool> CheckSkuUniqueAsync(string sku, int? excludeId = null, CancellationToken ct = default);
    Task<MedicineDetailDto> CreateMedicineAsync(CreateMedicineRequest request, CancellationToken ct = default);
    Task<MedicineDetailDto> UpdateMedicineAsync(int id, UpdateMedicineRequest request, CancellationToken ct = default);
    Task DeleteMedicineAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<CategoryDto>> GetCategoriesAsync(CancellationToken ct = default);
    Task<CategoryDto> CreateCategoryAsync(CreateCategoryRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<SupplierDto>> GetSuppliersAsync(CancellationToken ct = default);
    Task<SupplierDto> CreateSupplierAsync(CreateSupplierRequest request, CancellationToken ct = default);

    // StockService via Ocelot
    Task<IReadOnlyList<BatchDto>> GetBatchesAsync(int? medicineId = null, CancellationToken ct = default);
    Task<BatchDto> AddBatchAsync(CreateBatchRequest request, CancellationToken ct = default);
    Task<bool> CheckBatchNumberUniqueAsync(int medicineId, string batchNumber, CancellationToken ct = default);
    Task<int> GetAvailableStockForMedicineAsync(int medicineId, CancellationToken ct = default);
    Task<IReadOnlyList<StockMovementDto>> GetStockMovementsAsync(StockMovementType? movementType = null, string? query = null, CancellationToken ct = default);
    Task<FefoDeductApiResponse> DeductFefoAsync(FefoDeductApiRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<NearExpiryReportItemDto>> GetExpiringAsync(int days = 30, CancellationToken ct = default);
    Task<IReadOnlyList<ReorderSuggestionDto>> GetLowStockAsync(CancellationToken ct = default);
    Task<StockSummaryDto> GetStockSummaryAsync(CancellationToken ct = default);
    Task SyncCatalogAsync(CatalogSyncRequest request, CancellationToken ct = default);

    // OrderService via Ocelot
    Task<IReadOnlyList<SaleRecordDto>> GetSalesAsync(int count = 25, CancellationToken ct = default);
    Task<SaleRecordDto> RecordSaleAsync(RecordSaleApiRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<PurchaseOrderRecordDto>> GetPurchaseOrdersAsync(CancellationToken ct = default);
    Task<PurchaseOrderRecordDto> CreatePurchaseOrderAsync(CreatePurchaseOrderApiRequest request, CancellationToken ct = default);
    Task<PurchaseOrderRecordDto> ApprovePurchaseOrderAsync(int id, CancellationToken ct = default);
    Task<PurchaseOrderRecordDto> ReceivePurchaseOrderAsync(int id, CancellationToken ct = default);
    Task<OrderSummaryDto> GetOrderSummaryAsync(CancellationToken ct = default);
}

public sealed class PharmaGatewayClient : IPharmaGatewayClient
{
    private readonly HttpClient _http;
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    public PharmaGatewayClient(HttpClient http)
    {
        _http = http;
    }

    public async Task<IReadOnlyList<MedicineDto>> GetMedicinesAsync(
        string? query = null, int? categoryId = null, CancellationToken ct = default)
    {
        var qs = new List<string>();
        if (!string.IsNullOrWhiteSpace(query)) qs.Add($"q={Uri.EscapeDataString(query)}");
        if (categoryId.HasValue && categoryId.Value > 0) qs.Add($"categoryId={categoryId.Value}");
        var url = "/gateway/products/medicines" + (qs.Count > 0 ? "?" + string.Join("&", qs) : "");
        return await GetJsonAsync<List<MedicineDto>>(url, ct) ?? [];
    }

    public async Task<MedicineDetailDto?> GetMedicineByIdAsync(int id, CancellationToken ct = default)
    {
        try
        {
            using var resp = await _http.GetAsync($"/gateway/products/medicines/{id}", ct);
            if (resp.StatusCode == HttpStatusCode.NotFound) return null;
            await EnsureSuccessOrThrowAsync(resp, ct);
            return await resp.Content.ReadFromJsonAsync<MedicineDetailDto>(JsonOpts, ct);
        }
        catch (HttpRequestException ex)
        {
            throw new PharmaStockException($"API Gateway unavailable: {ex.Message}", "GATEWAY_UNAVAILABLE");
        }
    }

    public async Task<bool> CheckSkuUniqueAsync(string sku, int? excludeId = null, CancellationToken ct = default)
    {
        var url = $"/gateway/products/medicines/check-sku?sku={Uri.EscapeDataString(sku)}" +
                  (excludeId.HasValue ? $"&excludeId={excludeId.Value}" : "");
        var res = await GetJsonAsync<UniqueCheckResponse>(url, ct);
        return res?.Unique ?? true;
    }

    public async Task<MedicineDetailDto> CreateMedicineAsync(CreateMedicineRequest request, CancellationToken ct = default)
    {
        var created = await PostJsonAsync<CreateMedicineRequest, MedicineDetailDto>("/gateway/products/medicines", request, ct);
        await SyncCatalogAsync(new CatalogSyncRequest(
            created.Id, created.Name, created.Sku, created.ReorderLevel, created.TargetStockLevel, null, null), ct);
        return created;
    }

    public async Task<MedicineDetailDto> UpdateMedicineAsync(int id, UpdateMedicineRequest request, CancellationToken ct = default)
    {
        try
        {
            using var resp = await _http.PutAsJsonAsync($"/gateway/products/medicines/{id}", request, ct);
            await EnsureSuccessOrThrowAsync(resp, ct);
            var updated = (await resp.Content.ReadFromJsonAsync<MedicineDetailDto>(JsonOpts, ct))!;
            await SyncCatalogAsync(new CatalogSyncRequest(
                updated.Id, updated.Name, updated.Sku, updated.ReorderLevel, updated.TargetStockLevel, null, null), ct);
            return updated;
        }
        catch (HttpRequestException ex)
        {
            throw new PharmaStockException($"API Gateway unavailable: {ex.Message}", "GATEWAY_UNAVAILABLE");
        }
    }

    public async Task DeleteMedicineAsync(int id, CancellationToken ct = default)
    {
        try
        {
            using var resp = await _http.DeleteAsync($"/gateway/products/medicines/{id}", ct);
            await EnsureSuccessOrThrowAsync(resp, ct);
        }
        catch (HttpRequestException ex)
        {
            throw new PharmaStockException($"API Gateway unavailable: {ex.Message}", "GATEWAY_UNAVAILABLE");
        }
    }

    public async Task<IReadOnlyList<CategoryDto>> GetCategoriesAsync(CancellationToken ct = default)
        => await GetJsonAsync<List<CategoryDto>>("/gateway/products/categories", ct) ?? [];

    public Task<CategoryDto> CreateCategoryAsync(CreateCategoryRequest request, CancellationToken ct = default)
        => PostJsonAsync<CreateCategoryRequest, CategoryDto>("/gateway/products/categories", request, ct);

    public async Task<IReadOnlyList<SupplierDto>> GetSuppliersAsync(CancellationToken ct = default)
        => await GetJsonAsync<List<SupplierDto>>("/gateway/products/suppliers", ct) ?? [];

    public Task<SupplierDto> CreateSupplierAsync(CreateSupplierRequest request, CancellationToken ct = default)
        => PostJsonAsync<CreateSupplierRequest, SupplierDto>("/gateway/products/suppliers", request, ct);

    public async Task<IReadOnlyList<BatchDto>> GetBatchesAsync(int? medicineId = null, CancellationToken ct = default)
    {
        var url = "/gateway/stock/batches" + (medicineId.HasValue && medicineId.Value > 0 ? $"?medicineId={medicineId.Value}" : "");
        return await GetJsonAsync<List<BatchDto>>(url, ct) ?? [];
    }

    public Task<BatchDto> AddBatchAsync(CreateBatchRequest request, CancellationToken ct = default)
        => PostJsonAsync<CreateBatchRequest, BatchDto>("/gateway/stock/batches", request, ct);

    public async Task<bool> CheckBatchNumberUniqueAsync(int medicineId, string batchNumber, CancellationToken ct = default)
    {
        var res = await GetJsonAsync<UniqueCheckResponse>(
            $"/gateway/stock/batches/check-number?medicineId={medicineId}&batchNumber={Uri.EscapeDataString(batchNumber)}", ct);
        return res?.Unique ?? true;
    }

    public async Task<int> GetAvailableStockForMedicineAsync(int medicineId, CancellationToken ct = default)
    {
        var res = await GetJsonAsync<AvailableStockResponse>($"/gateway/stock/batches/available?medicineId={medicineId}", ct);
        return res?.Available ?? 0;
    }

    public async Task<IReadOnlyList<StockMovementDto>> GetStockMovementsAsync(
        StockMovementType? movementType = null, string? query = null, CancellationToken ct = default)
    {
        var qs = new List<string>();
        if (movementType.HasValue) qs.Add($"movementType={(int)movementType.Value}");
        if (!string.IsNullOrWhiteSpace(query)) qs.Add($"q={Uri.EscapeDataString(query)}");
        var url = "/gateway/stock/movements" + (qs.Count > 0 ? "?" + string.Join("&", qs) : "");
        return await GetJsonAsync<List<StockMovementDto>>(url, ct) ?? [];
    }

    public Task<FefoDeductApiResponse> DeductFefoAsync(FefoDeductApiRequest request, CancellationToken ct = default)
        => PostJsonAsync<FefoDeductApiRequest, FefoDeductApiResponse>("/gateway/stock/fefo-deduct", request, ct);

    public async Task<IReadOnlyList<NearExpiryReportItemDto>> GetExpiringAsync(int days = 30, CancellationToken ct = default)
        => await GetJsonAsync<List<NearExpiryReportItemDto>>($"/gateway/stock/expiring?days={days}", ct) ?? [];

    public async Task<IReadOnlyList<ReorderSuggestionDto>> GetLowStockAsync(CancellationToken ct = default)
        => await GetJsonAsync<List<ReorderSuggestionDto>>("/gateway/stock/low-stock", ct) ?? [];

    public async Task<StockSummaryDto> GetStockSummaryAsync(CancellationToken ct = default)
        => await GetJsonAsync<StockSummaryDto>("/gateway/stock/summary", ct) ?? new(0, 0, 0, 0);

    public async Task SyncCatalogAsync(CatalogSyncRequest request, CancellationToken ct = default)
    {
        try
        {
            using var resp = await _http.PostAsJsonAsync("/gateway/stock/catalog-sync", request, ct);
            await EnsureSuccessOrThrowAsync(resp, ct);
        }
        catch (HttpRequestException ex)
        {
            throw new PharmaStockException($"API Gateway unavailable: {ex.Message}", "GATEWAY_UNAVAILABLE");
        }
    }

    public async Task<IReadOnlyList<SaleRecordDto>> GetSalesAsync(int count = 25, CancellationToken ct = default)
        => await GetJsonAsync<List<SaleRecordDto>>($"/gateway/orders/sales?count={count}", ct) ?? [];

    public Task<SaleRecordDto> RecordSaleAsync(RecordSaleApiRequest request, CancellationToken ct = default)
        => PostJsonAsync<RecordSaleApiRequest, SaleRecordDto>("/gateway/orders/sales", request, ct);

    public async Task<IReadOnlyList<PurchaseOrderRecordDto>> GetPurchaseOrdersAsync(CancellationToken ct = default)
        => await GetJsonAsync<List<PurchaseOrderRecordDto>>("/gateway/orders/purchase-orders", ct) ?? [];

    public Task<PurchaseOrderRecordDto> CreatePurchaseOrderAsync(CreatePurchaseOrderApiRequest request, CancellationToken ct = default)
        => PostJsonAsync<CreatePurchaseOrderApiRequest, PurchaseOrderRecordDto>("/gateway/orders/purchase-orders", request, ct);

    public Task<PurchaseOrderRecordDto> ApprovePurchaseOrderAsync(int id, CancellationToken ct = default)
        => PostJsonAsync<object, PurchaseOrderRecordDto>($"/gateway/orders/purchase-orders/{id}/approve", new { }, ct);

    public Task<PurchaseOrderRecordDto> ReceivePurchaseOrderAsync(int id, CancellationToken ct = default)
        => PostJsonAsync<object, PurchaseOrderRecordDto>($"/gateway/orders/purchase-orders/{id}/receive", new { }, ct);

    public async Task<OrderSummaryDto> GetOrderSummaryAsync(CancellationToken ct = default)
        => await GetJsonAsync<OrderSummaryDto>("/gateway/orders/summary", ct) ?? new(0, 0m);

    private async Task<T?> GetJsonAsync<T>(string url, CancellationToken ct)
    {
        try
        {
            using var resp = await _http.GetAsync(url, ct);
            await EnsureSuccessOrThrowAsync(resp, ct);
            return await resp.Content.ReadFromJsonAsync<T>(JsonOpts, ct);
        }
        catch (HttpRequestException ex)
        {
            throw new PharmaStockException(
                $"API Gateway unreachable at {_http.BaseAddress}. Start ApiGateway and microservices ({ex.Message}).",
                "GATEWAY_UNAVAILABLE");
        }
    }

    private async Task<TOut> PostJsonAsync<TIn, TOut>(string url, TIn payload, CancellationToken ct)
    {
        try
        {
            using var resp = await _http.PostAsJsonAsync(url, payload, ct);
            await EnsureSuccessOrThrowAsync(resp, ct);
            return (await resp.Content.ReadFromJsonAsync<TOut>(JsonOpts, ct))!;
        }
        catch (HttpRequestException ex)
        {
            throw new PharmaStockException(
                $"API Gateway unreachable at {_http.BaseAddress}. Start ApiGateway and microservices ({ex.Message}).",
                "GATEWAY_UNAVAILABLE");
        }
    }

    private static async Task EnsureSuccessOrThrowAsync(HttpResponseMessage resp, CancellationToken ct)
    {
        if (resp.IsSuccessStatusCode) return;

        var body = await resp.Content.ReadAsStringAsync(ct);
        string? message = null;
        string errorCode = $"HTTP_{(int)resp.StatusCode}";

        if (!string.IsNullOrWhiteSpace(body))
        {
            try
            {
                using var doc = JsonDocument.Parse(body);
                if (doc.RootElement.TryGetProperty("message", out var m))
                {
                    message = m.GetString();
                }
                else if (doc.RootElement.TryGetProperty("title", out var t))
                {
                    message = t.GetString();
                }

                if (doc.RootElement.TryGetProperty("errorCode", out var ec))
                {
                    errorCode = ec.GetString() ?? errorCode;
                }
            }
            catch
            {
                message = body;
            }
        }

        throw new PharmaStockException(
            message ?? $"Gateway request failed with status {(int)resp.StatusCode} ({resp.ReasonPhrase}).",
            errorCode);
    }

    private sealed record UniqueCheckResponse(bool Unique);
    private sealed record AvailableStockResponse(int MedicineId, int Available);
}
