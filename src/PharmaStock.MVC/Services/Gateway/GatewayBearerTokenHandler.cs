using System.Net.Http.Headers;
using System.Security.Claims;
using PharmaStock.Shared.Constants;
using PharmaStock.Shared.Security;

namespace PharmaStock.MVC.Services.Gateway;

/// <summary>
/// Automatically mints and attaches a short-lived signed JWT representing the currently
/// authenticated MVC user (email, roles, and SupplierId) on outgoing Ocelot Gateway calls.
/// </summary>
public sealed class GatewayBearerTokenHandler : DelegatingHandler
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IConfiguration _configuration;

    public GatewayBearerTokenHandler(
        IHttpContextAccessor httpContextAccessor,
        IConfiguration configuration)
    {
        _httpContextAccessor = httpContextAccessor;
        _configuration = configuration;
    }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var user = _httpContextAccessor.HttpContext?.User;
        if (user?.Identity?.IsAuthenticated == true)
        {
            var email = user.FindFirstValue(ClaimTypes.Email)
                ?? user.Identity.Name
                ?? string.Empty;

            var roles = user.FindAll(ClaimTypes.Role).Select(c => c.Value).ToList();
            int? supplierId = int.TryParse(user.FindFirstValue(Roles.SupplierIdClaim), out int sid)
                ? sid
                : null;

            if (!string.IsNullOrWhiteSpace(email) && roles.Count > 0)
            {
                var jwt = JwtSettingsHelper.CreateJwtToken(
                    _configuration,
                    email,
                    roles,
                    supplierId,
                    TimeSpan.FromMinutes(15));

                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jwt);
            }
        }

        return base.SendAsync(request, cancellationToken);
    }
}
