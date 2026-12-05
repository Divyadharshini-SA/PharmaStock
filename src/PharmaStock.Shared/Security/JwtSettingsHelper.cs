using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using PharmaStock.Shared.Constants;

namespace PharmaStock.Shared.Security;

/// <summary>
/// Centralizes JWT signing key validation, TokenValidationParameters, and token issuance
/// across MVC, Ocelot ApiGateway, and all microservices.
/// </summary>
public static class JwtSettingsHelper
{
    public static string ResolveValidSigningKey(IConfiguration configuration)
    {
        var signingKey = configuration["Jwt:SigningKey"]
            ?? Environment.GetEnvironmentVariable("PHARMASTOCK_JWT_KEY");

        if (string.IsNullOrWhiteSpace(signingKey) || signingKey.Trim().Length < 32)
        {
            throw new InvalidOperationException(
                "Jwt:SigningKey (or PHARMASTOCK_JWT_KEY) is missing or weak. Configure a signing key of at least 32 characters using .NET User Secrets or environment variables.");
        }

        return signingKey.Trim();
    }

    public static TokenValidationParameters BuildTokenValidationParameters(IConfiguration configuration)
    {
        var keyBytes = Encoding.UTF8.GetBytes(ResolveValidSigningKey(configuration));
        return new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ClockSkew = TimeSpan.FromMinutes(1),
            ValidIssuer = configuration["Jwt:Issuer"] ?? "PharmaStock",
            ValidAudience = configuration["Jwt:Audience"] ?? "PharmaStockClients",
            IssuerSigningKey = new SymmetricSecurityKey(keyBytes)
        };
    }

    public static string CreateJwtToken(
        IConfiguration configuration,
        string email,
        IEnumerable<string> roles,
        int? supplierId = null,
        TimeSpan? lifetime = null)
    {
        var keyBytes = Encoding.UTF8.GetBytes(ResolveValidSigningKey(configuration));
        var creds = new SigningCredentials(new SymmetricSecurityKey(keyBytes), SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, email),
            new(JwtRegisteredClaimNames.Email, email),
            new(ClaimTypes.Name, email)
        };

        foreach (var role in roles.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        if (supplierId.HasValue)
        {
            claims.Add(new Claim(Roles.SupplierIdClaim, supplierId.Value.ToString()));
        }

        var token = new JwtSecurityToken(
            issuer: configuration["Jwt:Issuer"] ?? "PharmaStock",
            audience: configuration["Jwt:Audience"] ?? "PharmaStockClients",
            claims: claims,
            expires: DateTime.UtcNow.Add(lifetime ?? TimeSpan.FromHours(4)),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
