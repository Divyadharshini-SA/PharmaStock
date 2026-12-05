using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using MySql.Data.MySqlClient;
using PharmaStock.Shared.DTOs;
using PharmaStock.Shared.Security;
using PharmaStock.Shared.Utilities;

namespace PharmaStock.ProductService.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly IConfiguration _config;
    private readonly PasswordHasher<IdentityUser> _passwordHasher = new();

    public AuthController(IConfiguration config)
    {
        _config = config;
    }

    /// <summary>
    /// Authenticates user credentials (email + password) against the Identity store
    /// and issues a signed JWT containing only the user's verified roles and SupplierId.
    /// </summary>
    [HttpPost("token")]
    [AllowAnonymous]
    public async Task<IActionResult> IssueToken([FromBody] TokenLoginRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var identityConn = ConnectionStringHelper.ResolveMySqlConnectionString(
            _config, "IdentityDb", "pharmastock");

        string? userId = null;
        string? email = null;
        string? passwordHash = null;
        int? supplierId = null;
        DateTimeOffset? lockoutEnd = null;
        var roles = new List<string>();

        await using var conn = new MySqlConnection(identityConn);
        await conn.OpenAsync(ct);

        const string userSql = """
            SELECT Id, Email, PasswordHash, SupplierId, LockoutEnd
            FROM AspNetUsers
            WHERE NormalizedEmail = @normEmail
            LIMIT 1;
            """;

        await using (var cmd = new MySqlCommand(userSql, conn))
        {
            cmd.Parameters.AddWithValue("@normEmail", request.Email.Trim().ToUpperInvariant());
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            if (await reader.ReadAsync(ct))
            {
                userId = reader.GetString(0);
                email = reader.IsDBNull(1) ? request.Email : reader.GetString(1);
                passwordHash = reader.IsDBNull(2) ? null : reader.GetString(2);
                supplierId = reader.IsDBNull(3) ? null : reader.GetInt32(3);
                if (!reader.IsDBNull(4))
                {
                    lockoutEnd = reader.GetDateTime(4);
                }
            }
        }

        if (userId is null || string.IsNullOrWhiteSpace(passwordHash))
        {
            return Unauthorized(new { message = "Invalid email or password." });
        }

        if (lockoutEnd.HasValue && lockoutEnd.Value > DateTimeOffset.UtcNow)
        {
            return Unauthorized(new { message = "Account is temporarily locked due to multiple failed login attempts." });
        }

        var identityUser = new IdentityUser { Id = userId, Email = email, UserName = email };
        var verify = _passwordHasher.VerifyHashedPassword(identityUser, passwordHash, request.Password);
        if (verify == PasswordVerificationResult.Failed)
        {
            return Unauthorized(new { message = "Invalid email or password." });
        }

        const string rolesSql = """
            SELECT r.Name
            FROM AspNetUserRoles ur
            INNER JOIN AspNetRoles r ON r.Id = ur.RoleId
            WHERE ur.UserId = @userId;
            """;

        await using (var roleCmd = new MySqlCommand(rolesSql, conn))
        {
            roleCmd.Parameters.AddWithValue("@userId", userId);
            await using var reader = await roleCmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                roles.Add(reader.GetString(0));
            }
        }

        if (roles.Count == 0)
        {
            return Forbid();
        }

        var expires = DateTime.UtcNow.AddHours(4);
        var jwt = JwtSettingsHelper.CreateJwtToken(_config, email!, roles, supplierId, TimeSpan.FromHours(4));
        return Ok(new TokenLoginResponse(jwt, expires, roles, supplierId));
    }
}
