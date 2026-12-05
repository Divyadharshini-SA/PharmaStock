using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using PharmaStock.ProductService.Data;
using PharmaStock.Shared.Security;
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
    builder.Services.AddDistributedMemoryCache();
}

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

await ProductDbInitializer.EnsureCreatedAndSeedAsync(app.Services, connStr, app.Logger);

app.Run();
