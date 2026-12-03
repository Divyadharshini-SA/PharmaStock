using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using PharmaStock.Shared.Utilities;
using PharmaStock.StockService.Data;
using PharmaStock.StockService.Services;

var builder = WebApplication.CreateBuilder(args);

var connStr = ConnectionStringHelper.ResolveMySqlConnectionString(
    builder.Configuration,
    "StockDb",
    "pharmastock_stock");

builder.Services.AddDbContext<StockDbContext>(opt => opt.UseMySQL(connStr));
builder.Services.AddScoped<IServiceBusEventPublisher, ServiceBusEventPublisher>();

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
