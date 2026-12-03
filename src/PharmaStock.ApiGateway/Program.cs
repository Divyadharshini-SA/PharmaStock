using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Ocelot.DependencyInjection;
using Ocelot.Middleware;

var builder = WebApplication.CreateBuilder(args);

builder.Configuration.AddJsonFile("ocelot.json", optional: false, reloadOnChange: true);

var signingKey = builder.Configuration["Jwt:SigningKey"]
    ?? Environment.GetEnvironmentVariable("PHARMASTOCK_JWT_KEY")
    ?? string.Empty;

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer("Bearer", opt =>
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

builder.Services.AddOcelot(builder.Configuration);

var app = builder.Build();

app.Use(async (ctx, next) =>
{
    ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    ctx.Response.Headers["X-Frame-Options"] = "DENY";
    ctx.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    await next();
});

app.UseAuthentication();
await app.UseOcelot();

app.Run();
