using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using PharmaStock.ProductService.Data;
using PharmaStock.Shared.Utilities;

var builder = WebApplication.CreateBuilder(args);

var connStr = ConnectionStringHelper.ResolveMySqlConnectionString(
    builder.Configuration,
    "ProductDb",
    "pharmastock_product");

builder.Services.AddDbContext<ProductDbContext>(opt => opt.UseMySQL(connStr));

var redisConn = builder.Configuration.GetConnectionString("Redis");
if (!string.IsNullOrWhiteSpace(redisConn))
{
    builder.Services.AddStackExchangeRedisCache(opt => opt.Configuration = redisConn);
}
else
{
    // Lightweight local fallback when Redis isn't running on the developer's 8 GB RAM laptop
    builder.Services.AddDistributedMemoryCache();
}

var signingKey = builder.Configuration["Jwt:SigningKey"]
    ?? Environment.GetEnvironmentVariable("PHARMASTOCK_JWT_KEY")
    ?? string.Empty;

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(opt =>
    {
        opt.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"] ?? "PharmaStock",
            ValidAudience = builder.Configuration["Jwt:Audience"] ?? "PharmaStockClients",
            IssuerSigningKey = signingKey.Length >= 32
                ? new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey))
                : null
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddControllers();

var app = builder.Build();

app.Use(async (ctx, next) =>
{
    ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    ctx.Response.Headers["X-Frame-Options"] = "DENY";
    await next();
});

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.Run();
