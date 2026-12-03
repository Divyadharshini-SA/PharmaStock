using System.Diagnostics;
using Microsoft.AspNetCore.Mvc.Filters;

namespace PharmaStock.MVC.Filters;

/// <summary>
/// Custom ASP.NET Core Action Filter that logs controller actions, user identity, and execution duration.
/// </summary>
public sealed class AuditActionFilter : IAsyncActionFilter
{
    private readonly ILogger<AuditActionFilter> _logger;

    public AuditActionFilter(ILogger<AuditActionFilter> logger)
    {
        _logger = logger;
    }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var sw = Stopwatch.StartNew();
        var user = context.HttpContext.User.Identity?.Name ?? "Anonymous";
        var action = context.ActionDescriptor.DisplayName;

        var executed = await next();
        sw.Stop();

        if (executed.Exception is not null && !executed.ExceptionHandled)
        {
            _logger.LogError(
                executed.Exception,
                "Action {Action} by {User} failed after {ElapsedMs}ms",
                action, user, sw.ElapsedMilliseconds);
        }
        else
        {
            _logger.LogInformation(
                "Action {Action} by {User} completed in {ElapsedMs}ms (Method={Method})",
                action, user, sw.ElapsedMilliseconds, context.HttpContext.Request.Method);
        }
    }
}
