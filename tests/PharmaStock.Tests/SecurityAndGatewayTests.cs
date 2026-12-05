using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using PharmaStock.MVC.Controllers;
using PharmaStock.MVC.Data;
using PharmaStock.MVC.Models.Entities;
using PharmaStock.MVC.Models.ViewModels;
using PharmaStock.MVC.Services.Gateway;
using PharmaStock.OrderService.Controllers;
using PharmaStock.OrderService.Data;
using PharmaStock.Shared.Constants;
using PharmaStock.Shared.DTOs;
using PharmaStock.Shared.Enums;

namespace PharmaStock.Tests;

public class SecurityAndGatewayTests
{
    private static OrderDbContext CreateInMemoryOrderDb()
    {
        var opts = new DbContextOptionsBuilder<OrderDbContext>()
            .UseInMemoryDatabase($"OrderTestDb-{Guid.NewGuid()}")
            .Options;
        var db = new OrderDbContext(opts);

        db.PurchaseOrders.AddRange(
            new PurchaseOrderEntity { Id = 1, OrderNumber = "PO-SUP1", SupplierId = 1, TotalAmount = 100m, Status = PurchaseOrderStatus.PendingApproval },
            new PurchaseOrderEntity { Id = 2, OrderNumber = "PO-SUP2", SupplierId = 2, TotalAmount = 500m, Status = PurchaseOrderStatus.Approved }
        );
        db.Sales.Add(new SaleEntity { Id = 1, InvoiceNumber = "INV-1", TotalAmount = 999m, Status = SaleStatus.Completed });
        db.SaveChanges();
        return db;
    }

    [Fact]
    public async Task OrdersController_GetPurchaseOrders_IsolatesSupplierToOwnOrdersOnly()
    {
        using var db = CreateInMemoryOrderDb();
        var controller = new OrdersController(db)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                    [
                        new Claim(ClaimTypes.Name, "sup1@test.com"),
                        new Claim(ClaimTypes.Role, Roles.Supplier),
                        new Claim(Roles.SupplierIdClaim, "1")
                    ], "TestAuth"))
                }
            }
        };

        var result = await controller.GetPurchaseOrders(CancellationToken.None) as OkObjectResult;
        Assert.NotNull(result);
        var list = Assert.IsAssignableFrom<IReadOnlyList<PurchaseOrderRecordDto>>(result.Value);
        Assert.Single(list);
        Assert.Equal("PO-SUP1", list[0].OrderNumber);
        Assert.Equal(1, list[0].SupplierId);
    }

    [Fact]
    public async Task OrdersController_GetPurchaseOrders_ForbidsSupplierWithoutSupplierIdClaim()
    {
        using var db = CreateInMemoryOrderDb();
        var controller = new OrdersController(db)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                    [
                        new Claim(ClaimTypes.Name, "orphan-sup@test.com"),
                        new Claim(ClaimTypes.Role, Roles.Supplier)
                    ], "TestAuth"))
                }
            }
        };

        var result = await controller.GetPurchaseOrders(CancellationToken.None);
        Assert.IsType<ForbidResult>(result);
    }

    [Fact]
    public async Task OrdersController_GetSummary_HidesSalesRevenueFromSupplier()
    {
        using var db = CreateInMemoryOrderDb();
        var controller = new OrdersController(db)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                    [
                        new Claim(ClaimTypes.Role, Roles.Supplier),
                        new Claim(Roles.SupplierIdClaim, "1")
                    ], "TestAuth"))
                }
            }
        };

        var result = await controller.GetSummary(CancellationToken.None) as OkObjectResult;
        Assert.NotNull(result);
        var summary = Assert.IsType<OrderSummaryDto>(result.Value);
        Assert.Equal(1, summary.PendingPurchaseOrders);
        Assert.Equal(0m, summary.TotalSalesAmount);
    }

    [Fact]
    public async Task GatewayBearerTokenHandler_AttachesJwtForAuthenticatedUser_AndOmitsForAnonymous()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:SigningKey"] = "SuperSecurePharmaStockTestSigningKey_32CharsMin!",
                ["Jwt:Issuer"] = "PharmaStock",
                ["Jwt:Audience"] = "PharmaStockClients"
            })
            .Build();

        var accessor = new HttpContextAccessor
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.Email, "pharm@test.com"),
                    new Claim(ClaimTypes.Role, Roles.Pharmacist)
                ], "Identity"))
            }
        };

        var stub = new StubInnerHandler();
        var handler = new GatewayBearerTokenHandler(accessor, config) { InnerHandler = stub };
        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost:5100") };

        await client.GetAsync("/gateway/products/medicines");
        Assert.Equal("Bearer", stub.LastAuthScheme);
        Assert.False(string.IsNullOrWhiteSpace(stub.LastAuthParam));

        // Unauthenticated context must NOT attach a Bearer token
        accessor.HttpContext = new DefaultHttpContext();
        await client.GetAsync("/gateway/products/medicines");
        Assert.Null(stub.LastAuthScheme);
    }

    [Fact]
    public async Task AccountController_Register_RejectsPublicAdminRole()
    {
        var dbOpts = new DbContextOptionsBuilder<PharmaStockDbContext>()
            .UseInMemoryDatabase($"AuthDb-{Guid.NewGuid()}")
            .Options;
        using var db = new PharmaStockDbContext(dbOpts);

        var store = new Mock<IUserStore<ApplicationUser>>();
        var userManager = new Mock<UserManager<ApplicationUser>>(
            store.Object, null!, null!, null!, null!, null!, null!, null!, null!);
        var contextAccessor = new Mock<IHttpContextAccessor>();
        var claimsFactory = new Mock<IUserClaimsPrincipalFactory<ApplicationUser>>();
        var signInManager = new Mock<SignInManager<ApplicationUser>>(
            userManager.Object, contextAccessor.Object, claimsFactory.Object, null!, null!, null!, null!);
        var roleStore = new Mock<IRoleStore<IdentityRole>>();
        var roleManager = new Mock<RoleManager<IdentityRole>>(
            roleStore.Object, null!, null!, null!, null!);

        var controller = new AccountController(userManager.Object, signInManager.Object, roleManager.Object, db);
        var model = new RegisterViewModel
        {
            FullName = "Hacker",
            Email = "hacker@test.com",
            Password = "Password123",
            ConfirmPassword = "Password123",
            Role = Roles.Admin
        };

        var result = await controller.Register(model);
        var view = Assert.IsType<ViewResult>(result);
        Assert.False(controller.ModelState.IsValid);
        userManager.Verify(u => u.CreateAsync(It.IsAny<ApplicationUser>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task PharmaGatewayClient_RoutesProductStockAndOrderCallsThroughGatewayPaths()
    {
        var paths = new List<string>();
        var router = new RecordingGatewayHandler(paths);
        using var http = new HttpClient(router) { BaseAddress = new Uri("http://localhost:5100") };
        var gw = new PharmaGatewayClient(http);

        await gw.GetMedicinesAsync("Amox");
        await gw.GetBatchesAsync(1);
        await gw.GetPurchaseOrdersAsync();

        Assert.Contains("/gateway/products/medicines?q=Amox", paths);
        Assert.Contains("/gateway/stock/batches?medicineId=1", paths);
        Assert.Contains("/gateway/orders/purchase-orders", paths);
    }

    [Fact]
    public void SharedApiRequestRecords_ValidateParametersWithoutRecordPropertyMetadataException()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddControllers();
        using var provider = services.BuildServiceProvider();

        var validator = provider.GetRequiredService<IObjectModelValidator>();
        var actionContext = new ActionContext();

        object[] sampleDtos =
        [
            new TokenLoginRequest("admin@test.com", "Pass123!"),
            new CreateCategoryRequest("Antibiotics", "Notes"),
            new CreateSupplierRequest("MedSupply", "Alice", "alice@test.com", "555-0100", "123 St", 7),
            new CreateMedicineRequest("Amoxicillin", "Amoxicillin", "AMX-1", 1, 10, 100, 12.50m, "Desc"),
            new UpdateMedicineRequest("Amoxicillin", "Amoxicillin", "AMX-1", 1, 10, 100, 12.50m, "Desc", true),
            new CreateBatchRequest(
                1,
                1,
                "B-001",
                DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-10)),
                DateOnly.FromDateTime(DateTime.UtcNow.AddDays(90)),
                5.00m,
                8.00m,
                50),
            new FefoDeductApiRequest(1, 5, "SALE-001"),
            new CreatePurchaseOrderApiRequest(1, 1, 20, 8.50m, "Restock")
        ];

        foreach (var dto in sampleDtos)
        {
            validator.Validate(actionContext, new ValidationStateDictionary(), string.Empty, dto);
        }

        Assert.True(actionContext.ModelState.IsValid);

        // Verify constructor-parameter DataAnnotations still enforce validation rules
        var invalidContext = new ActionContext();
        validator.Validate(
            invalidContext,
            new ValidationStateDictionary(),
            string.Empty,
            new CreatePurchaseOrderApiRequest(1, 1, 0, 8.50m, "Invalid quantity"));
        Assert.False(invalidContext.ModelState.IsValid);
    }

    private sealed class RecordingGatewayHandler : HttpMessageHandler
    {
        private readonly List<string> _paths;
        public RecordingGatewayHandler(List<string> paths) => _paths = paths;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            _paths.Add(request.RequestUri!.PathAndQuery);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("[]", Encoding.UTF8, "application/json")
            });
        }
    }

    private sealed class StubInnerHandler : HttpMessageHandler
    {
        public string? LastAuthScheme { get; private set; }
        public string? LastAuthParam { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastAuthScheme = request.Headers.Authorization?.Scheme;
            LastAuthParam = request.Headers.Authorization?.Parameter;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }
    }
}
