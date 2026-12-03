using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using PharmaStock.Shared.Constants;

namespace PharmaStock.ProductService.Controllers;

public sealed record TokenRequest(string Email, string Role);

[ApiController]
[Route("api/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly IConfiguration _config;
    private readonly IHostEnvironment _env;

    public AuthController(IConfiguration config, IHostEnvironment env)
    {
        _config = config;
        _env = env;
    }

    /// <summary>
    /// Issues a signed JWT for local/dev API &amp; Postman verification using the configured signing key.
    /// In production, integrate with ASP.NET Core Identity / Entra ID and Azure Key Vault.
    /// </summary>
    [HttpPost("token")]
    [AllowAnonymous]
    public IActionResult IssueToken([FromBody] TokenRequest request)
    {
        if (!_env.IsDevelopment())
        {
            return Forbid();
        }

        if (string.IsNullOrWhiteSpace(request.Email) || !Roles.All.Contains(request.Role))
        {
            return BadRequest(new { message = "Valid email and role (Admin, Pharmacist, or Supplier) are required." });
        }

        var signingKey = _config["Jwt:SigningKey"]
            ?? Environment.GetEnvironmentVariable("PHARMASTOCK_JWT_KEY");

        if (string.IsNullOrWhiteSpace(signingKey) || signingKey.Length < 32)
        {
            return Problem(
                title: "JWT signing key not configured",
                detail: "Configure Jwt:SigningKey via User Secrets, Azure Key Vault, or PHARMASTOCK_JWT_KEY (>= 32 chars).",
                statusCode: 500);
        }

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, request.Email),
            new Claim(JwtRegisteredClaimNames.Email, request.Email),
            new Claim(ClaimTypes.Name, request.Email),
            new Claim(ClaimTypes.Role, request.Role)
        };

        var token = new JwtSecurityToken(
            issuer: _config["Jwt:Issuer"] ?? "PharmaStock",
            audience: _config["Jwt:Audience"] ?? "PharmaStockClients",
            claims: claims,
            expires: DateTime.UtcNow.AddHours(4),
            signingCredentials: creds);

        return Ok(new
        {
            accessToken = new JwtSecurityTokenHandler().WriteToken(token),
            expiresUtc = token.ValidTo,
            role = request.Role
        });
    }
}
