using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using PharmaStock.Shared.Security;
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

var tokenValidationParams = JwtSettingsHelper.BuildTokenValidationParameters(builder.Configuration);

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(opt =>
    {
        opt.TokenValidationParameters = tokenValidationParams;
    });

builder.Services.AddAuthorization();
builder.Services.AddControllers();

var app = builder.Build();

app.Use(async (ctx, next) =>
{
    ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    ctx.Response.Headers["X-Frame-Options"] = "DENY";
    ctx.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    ctx.Response.Headers["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'";
    await next();
});

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

await StockDbInitializer.EnsureCreatedAndSeedAsync(app.Services, connStr, app.Logger);

app.Run();
