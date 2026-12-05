using System.ComponentModel.DataAnnotations;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.Extensions.Configuration;
using PharmaStock.Shared.BusinessLogic;
using PharmaStock.Shared.Constants;
using PharmaStock.Shared.Enums;
using PharmaStock.Shared.Exceptions;
using PharmaStock.Shared.Security;
using PharmaStock.Shared.Utilities;
using PharmaStock.Shared.Validation;

namespace PharmaStock.Tests;

public class SharedDomainTests
{
    [Fact]
    public void FefoAllocator_PicksEarliestNonExpiredBatchFirst()
    {
        var today = new DateOnly(2026, 12, 2);
        var batches = new[]
        {
            new FefoBatchCandidate(10, 1, "B-LATE", new DateOnly(2027, 6, 1), 20, 5.00m),
            new FefoBatchCandidate(11, 1, "B-EXPIRED", new DateOnly(2026, 12, 1), 50, 5.00m),
            new FefoBatchCandidate(12, 1, "B-SOON", new DateOnly(2027, 1, 15), 10, 5.00m),
            new FefoBatchCandidate(13, 1, "B-EMPTY", new DateOnly(2026, 12, 20), 0, 5.00m)
        };

        var result = FefoAllocator.Allocate(1, 15, batches, today);

        Assert.Equal(2, result.Count);
        Assert.Equal(12, result[0].BatchId);
        Assert.Equal(10, result[0].DeductedQuantity);
        Assert.Equal(10, result[1].BatchId);
        Assert.Equal(5, result[1].DeductedQuantity);
    }

    [Fact]
    public void FefoAllocator_ThrowsInsufficientStock_WhenOnlyExpiredOrInsufficientExists()
    {
        var today = new DateOnly(2026, 12, 2);
        var batches = new[]
        {
            new FefoBatchCandidate(1, 5, "B-EXP", new DateOnly(2026, 11, 30), 100, 10m),
            new FefoBatchCandidate(2, 5, "B-OK", new DateOnly(2027, 3, 1), 4, 10m)
        };

        var ex = Assert.Throws<InsufficientStockException>(() => FefoAllocator.Allocate(5, 10, batches, today));
        Assert.Equal(5, ex.MedicineId);
        Assert.Equal(10, ex.RequestedQuantity);
        Assert.Equal(4, ex.AvailableQuantity);
    }

    [Fact]
    public void ReorderCalculator_ComputesSuggestedQtyAndExpiryBuckets()
    {
        Assert.Equal(85, ReorderCalculator.CalculateSuggestedQuantity(15, 20, 100));
        Assert.Equal(0, ReorderCalculator.CalculateSuggestedQuantity(25, 20, 100));

        var today = new DateOnly(2026, 12, 2);
        Assert.Equal(ExpiryBucket.Expired, ReorderCalculator.ClassifyExpiry(today, today));
        Assert.Equal(ExpiryBucket.Within7Days, ReorderCalculator.ClassifyExpiry(today.AddDays(5), today));
        Assert.Equal(ExpiryBucket.Within30Days, ReorderCalculator.ClassifyExpiry(today.AddDays(20), today));
        Assert.Equal(ExpiryBucket.Within60Days, ReorderCalculator.ClassifyExpiry(today.AddDays(45), today));
        Assert.Equal(ExpiryBucket.Healthy, ReorderCalculator.ClassifyExpiry(today.AddDays(90), today));
    }

    [Fact]
    public void CustomValidationAttributes_EnforceFutureAndAfterDates()
    {
        var model = new DummyBatchValidationModel
        {
            Mfg = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-10)),
            Exp = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1))
        };

        var results = new List<ValidationResult>();
        bool isValid = Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);

        Assert.False(isValid);
        Assert.NotEmpty(results);
    }

    [Fact]
    public void CsvSerializer_RoundTripsQuotedValues()
    {
        var items = new[] { new { Name = "Paracetamol, 500mg", Qty = 42 } };
        var csv = CsvSerializer.Export(items);
        var parsed = CsvSerializer.ParseWithHeaders(csv);

        Assert.Single(parsed);
        Assert.Equal("Paracetamol, 500mg", parsed[0]["Name"]);
        Assert.Equal("42", parsed[0]["Qty"]);
    }

    [Fact]
    public void JwtSettingsHelper_Throws_WhenSigningKeyMissingOrWeak()
    {
        var emptyConfig = new ConfigurationBuilder().AddInMemoryCollection().Build();
        Assert.Throws<InvalidOperationException>(() => JwtSettingsHelper.ResolveValidSigningKey(emptyConfig));

        var weakConfig = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Jwt:SigningKey"] = "short-key" })
            .Build();
        Assert.Throws<InvalidOperationException>(() => JwtSettingsHelper.ResolveValidSigningKey(weakConfig));
    }

    [Fact]
    public void JwtSettingsHelper_IncludesRolesAndSupplierClaim_WhenValid()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:SigningKey"] = "SuperSecurePharmaStockTestSigningKey_32CharsMin!",
                ["Jwt:Issuer"] = "PharmaStock",
                ["Jwt:Audience"] = "PharmaStockClients"
            })
            .Build();

        var tokenStr = JwtSettingsHelper.CreateJwtToken(config, "sup@test.com", [Roles.Supplier], supplierId: 7);
        var handler = new JwtSecurityTokenHandler();
        var principal = handler.ValidateToken(tokenStr, JwtSettingsHelper.BuildTokenValidationParameters(config), out _);

        Assert.True(principal.IsInRole(Roles.Supplier));
        Assert.Equal("7", principal.FindFirst(Roles.SupplierIdClaim)?.Value);
    }

    private sealed class DummyBatchValidationModel
    {
        public DateOnly Mfg { get; set; }

        [FutureDate]
        [DateAfter(nameof(Mfg))]
        public DateOnly Exp { get; set; }
    }
}
