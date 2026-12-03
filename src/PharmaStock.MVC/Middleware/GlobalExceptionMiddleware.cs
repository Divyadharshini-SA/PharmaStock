using System.Net;
using System.Text.Json;
using PharmaStock.Shared.Exceptions;

namespace PharmaStock.MVC.Middleware;

/// <summary>
/// Global error handling middleware translating domain exceptions and unexpected failures
/// into clean JSON for AJAX/API calls or friendly MVC redirects/error pages.
/// </summary>
public sealed class GlobalExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionMiddleware> _logger;

    public GlobalExceptionMiddleware(RequestDelegate next, ILogger<GlobalExceptionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (PharmaStockException ex)
        {
            _logger.LogWarning(ex, "Domain rule violation ({ErrorCode}): {Message}", ex.ErrorCode, ex.Message);
            await HandleExceptionAsync(context, HttpStatusCode.BadRequest, ex.Message, ex.ErrorCode);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception on {Path}", context.Request.Path);
            await HandleExceptionAsync(
                context,
                HttpStatusCode.InternalServerError,
                "An unexpected error occurred while processing your request.",
                "INTERNAL_ERROR");
        }
    }

    private static async Task HandleExceptionAsync(
        HttpContext context, HttpStatusCode statusCode, string message, string errorCode)
    {
        bool isAjax = string.Equals(
            context.Request.Headers["X-Requested-With"],
            "XMLHttpRequest",
            StringComparison.OrdinalIgnoreCase)
            || context.Request.Path.StartsWithSegments("/api");

        if (isAjax)
        {
            context.Response.StatusCode = (int)statusCode;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync(JsonSerializer.Serialize(new
            {
                success = false,
                errorCode,
                message
            }));
            return;
        }

        context.Response.Redirect($"/Home/Error?message={Uri.EscapeDataString(message)}");
    }
}
