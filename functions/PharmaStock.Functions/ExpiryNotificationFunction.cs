using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace PharmaStock.Functions;

/// <summary>
/// Timer-triggered Azure Function running daily at 06:00 UTC to check near-expiry medicines.
/// </summary>
public sealed class ExpiryNotificationFunction
{
    private readonly ILogger<ExpiryNotificationFunction> _logger;
    private readonly IHttpClientFactory _httpFactory;

    public ExpiryNotificationFunction(ILogger<ExpiryNotificationFunction> logger, IHttpClientFactory httpFactory)
    {
        _logger = logger;
        _httpFactory = httpFactory;
    }

    [Function("ExpiryNotificationTimer")]
    public async Task Run([TimerTrigger("0 0 6 * * *")] TimerInfo timerInfo, CancellationToken ct)
    {
        _logger.LogInformation("ExpiryNotificationTimer triggered at {UtcNow}", DateTime.UtcNow);

        var stockBaseUrl = Environment.GetEnvironmentVariable("STOCK_SERVICE_URL");
        if (string.IsNullOrWhiteSpace(stockBaseUrl))
        {
            _logger.LogInformation("STOCK_SERVICE_URL not configured; skipping remote expiry fetch.");
            return;
        }

        var client = _httpFactory.CreateClient();
        var response = await client.GetAsync($"{stockBaseUrl.TrimEnd('/')}/api/stock/expiring?days=30", ct);
        _logger.LogInformation("Fetched expiring medicines from StockService. Status={StatusCode}", response.StatusCode);
    }
}
