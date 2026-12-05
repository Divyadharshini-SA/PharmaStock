using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PharmaStock.MVC.Data;
using PharmaStock.MVC.Filters;
using PharmaStock.MVC.Middleware;
using PharmaStock.MVC.Models.Entities;
using PharmaStock.MVC.Repositories;
using PharmaStock.MVC.Services;
using PharmaStock.MVC.Services.Gateway;
using PharmaStock.Shared.Constants;
using PharmaStock.Shared.Security;
using PharmaStock.Shared.Utilities;

var builder = WebApplication.CreateBuilder(args);

// Fail fast on startup if JWT signing key is missing or weak
JwtSettingsHelper.ResolveValidSigningKey(builder.Configuration);

var connectionString = ConnectionStringHelper.ResolveMySqlConnectionString(
    builder.Configuration,
    "DefaultConnection",
    "pharmastock");

builder.Services.AddDbContext<PharmaStockDbContext>(options =>
    options.UseMySQL(connectionString));

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = false;
        options.Password.RequiredLength = 8;
        options.User.RequireUniqueEmail = true;
    })
    .AddEntityFrameworkStores<PharmaStockDbContext>()
    .AddClaimsPrincipalFactory<PharmaUserClaimsPrincipalFactory>()
    .AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
});

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(Policies.RequireAdmin, p => p.RequireRole(Roles.Admin));
    options.AddPolicy(Policies.RequireStaff, p => p.RequireRole(Roles.Admin, Roles.Pharmacist));
    options.AddPolicy(Policies.RequireSupplierOrAdmin, p => p.RequireRole(Roles.Admin, Roles.Supplier));
});

builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

// Repositories & Unit of Work
builder.Services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();
builder.Services.AddScoped<IMedicineRepository, MedicineRepository>();
builder.Services.AddScoped<IBatchRepository, BatchRepository>();
builder.Services.AddScoped<IPurchaseOrderRepository, PurchaseOrderRepository>();
builder.Services.AddScoped<ISaleRepository, SaleRepository>();

// Services & Event Publisher
builder.Services.AddScoped<IStockAlertPublisher, StockAlertPublisher>();
builder.Services.AddScoped<IMedicineService, MedicineService>();
builder.Services.AddScoped<IBatchService, BatchService>();
builder.Services.AddScoped<ISaleService, SaleService>();
builder.Services.AddScoped<IReorderService, ReorderService>();
builder.Services.AddScoped<IReportService, ReportService>();

builder.Services.AddHttpContextAccessor();
builder.Services.AddTransient<GatewayBearerTokenHandler>();
builder.Services.AddHttpClient<IPharmaGatewayClient, PharmaGatewayClient>(client =>
{
    var baseUrl = builder.Configuration["ApiGateway:BaseUrl"] ?? "http://localhost:5100";
    client.BaseAddress = new Uri(baseUrl.TrimEnd('/'));
    client.Timeout = TimeSpan.FromSeconds(15);
}).AddHttpMessageHandler<GatewayBearerTokenHandler>();

builder.Services.AddScoped<AuditActionFilter>();
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.AddService<AuditActionFilter>();
});

var app = builder.Build();

// Wire delegate/event handler for automatic reorder detection after FEFO sales
app.Use(async (context, next) =>
{
    var publisher = context.RequestServices.GetRequiredService<IStockAlertPublisher>();
    var reorderService = context.RequestServices.GetRequiredService<IReorderService>();
    publisher.LowStockDetected += async (_, alert) =>
    {
        await reorderService.TryAutoGeneratePurchaseOrderAsync(alert.MedicineId, "FEFO-AutoReorder");
    };

    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "SAMEORIGIN";
    context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    context.Response.Headers["X-XSS-Protection"] = "0";
    context.Response.Headers["Content-Security-Policy"] =
        "default-src 'self'; style-src 'self' 'unsafe-inline' https://cdn.jsdelivr.net; font-src 'self' https://cdn.jsdelivr.net; script-src 'self' 'unsafe-inline'; img-src 'self' data:;";

    await next();
});

app.UseMiddleware<GlobalExceptionMiddleware>();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseSession();
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

// Custom conventional route
app.MapControllerRoute(
    name: "dashboardSettingsRoute",
    pattern: "preferences",
    defaults: new { controller = "Home", action = "Settings" });

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

await DbSeeder.TrySeedAsync(app.Services, app.Configuration, app.Logger);

app.Run();
