using System.Linq.Expressions;
using Moq;
using PharmaStock.MVC.Models.Entities;
using PharmaStock.MVC.Repositories;
using PharmaStock.MVC.Services;
using PharmaStock.Shared.DTOs;
using PharmaStock.Shared.Enums;
using PharmaStock.Shared.Events;
using PharmaStock.Shared.Exceptions;

namespace PharmaStock.Tests;

public class MvcServiceTests
{
    private static Mock<IUnitOfWork> CreateImmediateUnitOfWorkMock()
    {
        var uow = new Mock<IUnitOfWork>();
        uow.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>()))
           .Returns<Func<CancellationToken, Task>, CancellationToken>((fn, ct) => fn(ct));
        uow.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        return uow;
    }

    [Fact]
    public async Task MedicineService_CreateAsync_Succeeds_WhenSkuUnique()
    {
        var medRepo = new Mock<IMedicineRepository>();
        var catRepo = new Mock<IRepository<Category>>();
        medRepo.Setup(r => r.FindAsync(It.IsAny<Expression<Func<Medicine, bool>>>(), It.IsAny<CancellationToken>()))
               .ReturnsAsync(Array.Empty<Medicine>());
        medRepo.Setup(r => r.AddAsync(It.IsAny<Medicine>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        medRepo.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var svc = new MedicineService(medRepo.Object, catRepo.Object);
        var med = new Medicine { Name = "Ibuprofen 400mg", GenericName = "Ibuprofen", Sku = "MED-IBU-400", CategoryId = 1, UnitPrice = 6.50m };

        var created = await svc.CreateAsync(med);

        Assert.Equal("MED-IBU-400", created.Sku);
        medRepo.Verify(r => r.AddAsync(med, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task MedicineService_CreateAsync_Throws_WhenSkuDuplicate()
    {
        var medRepo = new Mock<IMedicineRepository>();
        var catRepo = new Mock<IRepository<Category>>();
        medRepo.Setup(r => r.FindAsync(It.IsAny<Expression<Func<Medicine, bool>>>(), It.IsAny<CancellationToken>()))
               .ReturnsAsync(new[] { new Medicine { Id = 99, Sku = "MED-DUP" } });

        var svc = new MedicineService(medRepo.Object, catRepo.Object);
        var med = new Medicine { Name = "Dup", GenericName = "Dup", Sku = "MED-DUP", CategoryId = 1, UnitPrice = 5m };

        await Assert.ThrowsAsync<PharmaStockException>(() => svc.CreateAsync(med));
    }

    [Fact]
    public async Task MedicineService_ImportCsvAsync_ImportsNewAndSkipsExisting()
    {
        var medRepo = new Mock<IMedicineRepository>();
        var catRepo = new Mock<IRepository<Category>>();
        catRepo.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>()))
               .ReturnsAsync(new[] { new Category { Id = 1, Name = "General" } });

        medRepo.SetupSequence(r => r.FindAsync(It.IsAny<Expression<Func<Medicine, bool>>>(), It.IsAny<CancellationToken>()))
               .ReturnsAsync(new[] { new Medicine { Id = 1, Sku = "SKU-OLD" } })
               .ReturnsAsync(Array.Empty<Medicine>());

        var svc = new MedicineService(medRepo.Object, catRepo.Object);
        var csv = "Name,GenericName,Sku,ReorderLevel,TargetStockLevel,UnitPrice\nOldMed,Old,SKU-OLD,10,50,5.0\nNewMed,New,SKU-NEW,15,80,9.5\n";

        int count = await svc.ImportCsvAsync(csv, 1);

        Assert.Equal(1, count);
        medRepo.Verify(r => r.AddAsync(It.Is<Medicine>(m => m.Sku == "SKU-NEW"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task BatchService_AddBatchAsync_Succeeds_AndRecordsReceiptMovement()
    {
        var batchRepo = new Mock<IBatchRepository>();
        var medRepo = new Mock<IMedicineRepository>();
        var movRepo = new Mock<IRepository<StockMovement>>();
        var uow = CreateImmediateUnitOfWorkMock();

        medRepo.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(new Medicine { Id = 1, Name = "Amoxicillin" });
        batchRepo.Setup(r => r.BatchExistsAsync(1, "B-001", It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var svc = new BatchService(batchRepo.Object, medRepo.Object, movRepo.Object, uow.Object);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var req = new CreateBatchRequest(1, 1, "B-001", today.AddDays(-10), today.AddMonths(12), 5m, 10m, 50);

        var batch = await svc.AddBatchAsync(req, "admin@test");

        Assert.Equal(50, batch.AvailableQuantity);
        movRepo.Verify(r => r.AddAsync(
            It.Is<StockMovement>(sm => sm.MovementType == StockMovementType.PurchaseReceipt && sm.QuantityDelta == 50),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task BatchService_AddBatchAsync_ThrowsDuplicateBatchException_WhenDuplicate()
    {
        var batchRepo = new Mock<IBatchRepository>();
        var medRepo = new Mock<IMedicineRepository>();
        var movRepo = new Mock<IRepository<StockMovement>>();
        var uow = CreateImmediateUnitOfWorkMock();

        medRepo.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(new Medicine { Id = 1 });
        batchRepo.Setup(r => r.BatchExistsAsync(1, "B-DUP", It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var svc = new BatchService(batchRepo.Object, medRepo.Object, movRepo.Object, uow.Object);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var req = new CreateBatchRequest(1, 1, "B-DUP", today.AddDays(-10), today.AddMonths(12), 5m, 10m, 20);

        await Assert.ThrowsAsync<DuplicateBatchException>(() => svc.AddBatchAsync(req, "admin"));
    }

    [Fact]
    public async Task BatchService_AddBatchAsync_ThrowsInvalidExpiryException_WhenExpired()
    {
        var svc = new BatchService(
            Mock.Of<IBatchRepository>(),
            Mock.Of<IMedicineRepository>(),
            Mock.Of<IRepository<StockMovement>>(),
            CreateImmediateUnitOfWorkMock().Object);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var req = new CreateBatchRequest(1, 1, "B-EXP", today.AddMonths(-6), today.AddDays(-1), 5m, 10m, 20);

        await Assert.ThrowsAsync<InvalidExpiryException>(() => svc.AddBatchAsync(req, "admin"));
    }

    [Fact]
    public async Task SaleService_ProcessFefoSaleAsync_DeductsEarliestBatchAndRaisesLowStockEvent()
    {
        var medRepo = new Mock<IMedicineRepository>();
        var batchRepo = new Mock<IBatchRepository>();
        var saleRepo = new Mock<ISaleRepository>();
        var movRepo = new Mock<IRepository<StockMovement>>();
        var publisher = new Mock<IStockAlertPublisher>();
        var uow = CreateImmediateUnitOfWorkMock();

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var med = new Medicine
        {
            Id = 1,
            Name = "Amoxicillin",
            Sku = "AMX-500",
            ReorderLevel = 20,
            TargetStockLevel = 100,
            MedicineSuppliers = [new MedicineSupplier { MedicineId = 1, SupplierId = 2, IsPreferred = true }]
        };

        var b1 = new Batch { Id = 101, MedicineId = 1, BatchNumber = "B-EARLY", ExpiryDate = today.AddDays(10), AvailableQuantity = 10, SellingPrice = 12m };
        var b2 = new Batch { Id = 102, MedicineId = 1, BatchNumber = "B-LATE", ExpiryDate = today.AddDays(90), AvailableQuantity = 20, SellingPrice = 12m };

        medRepo.Setup(r => r.GetByIdWithDetailsAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(med);
        batchRepo.Setup(r => r.GetEligibleBatchesForMedicineAsync(1, It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(new[] { b1, b2 });

        var svc = new SaleService(medRepo.Object, batchRepo.Object, saleRepo.Object, movRepo.Object, uow.Object, publisher.Object);
        var res = await svc.ProcessFefoSaleAsync(new CreateSaleRequest("Alice", "RX-1", [new SaleLineRequest(1, 15)]), "pharm");

        Assert.Equal(180m, res.TotalAmount);
        Assert.Equal(0, b1.AvailableQuantity);
        Assert.Equal(15, b2.AvailableQuantity); // 15 remaining <= ReorderLevel 20
        publisher.Verify(p => p.PublishLowStockAsync(It.Is<StockBelowReorderEvent>(e => e.MedicineId == 1 && e.AvailableStock == 15)), Times.Once);
    }

    [Fact]
    public async Task SaleService_ProcessFefoSaleAsync_ThrowsInsufficientStock_WhenStockTooLow()
    {
        var medRepo = new Mock<IMedicineRepository>();
        var batchRepo = new Mock<IBatchRepository>();
        var uow = CreateImmediateUnitOfWorkMock();

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        medRepo.Setup(r => r.GetByIdWithDetailsAsync(1, It.IsAny<CancellationToken>()))
               .ReturnsAsync(new Medicine { Id = 1, Name = "Amoxicillin" });
        batchRepo.Setup(r => r.GetEligibleBatchesForMedicineAsync(1, It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(new[] { new Batch { Id = 1, MedicineId = 1, BatchNumber = "B1", ExpiryDate = today.AddDays(20), AvailableQuantity = 5, SellingPrice = 10m } });

        var svc = new SaleService(
            medRepo.Object, batchRepo.Object, Mock.Of<ISaleRepository>(),
            Mock.Of<IRepository<StockMovement>>(), uow.Object, Mock.Of<IStockAlertPublisher>());

        await Assert.ThrowsAsync<InsufficientStockException>(() =>
            svc.ProcessFefoSaleAsync(new CreateSaleRequest(null, null, [new SaleLineRequest(1, 12)]), "pharm"));
    }

    [Fact]
    public async Task SaleService_ProcessFefoSaleAsync_Throws_WhenNoItems()
    {
        var svc = new SaleService(
            Mock.Of<IMedicineRepository>(), Mock.Of<IBatchRepository>(), Mock.Of<ISaleRepository>(),
            Mock.Of<IRepository<StockMovement>>(), CreateImmediateUnitOfWorkMock().Object, Mock.Of<IStockAlertPublisher>());

        await Assert.ThrowsAsync<PharmaStockException>(() =>
            svc.ProcessFefoSaleAsync(new CreateSaleRequest(null, null, []), "pharm"));
    }

    [Fact]
    public async Task ReorderService_GeneratePurchaseOrderAsync_Throws_WhenActivePoExists()
    {
        var poRepo = new Mock<IPurchaseOrderRepository>();
        poRepo.Setup(r => r.HasActivePurchaseOrderForMedicineAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var svc = new ReorderService(
            Mock.Of<IMedicineRepository>(), poRepo.Object, Mock.Of<IRepository<Supplier>>(),
            Mock.Of<IBatchRepository>(), Mock.Of<IRepository<StockMovement>>(), CreateImmediateUnitOfWorkMock().Object);

        await Assert.ThrowsAsync<DuplicateActivePurchaseOrderException>(() =>
            svc.GeneratePurchaseOrderAsync(1, 1, 50, "admin"));
    }

    [Fact]
    public async Task ReorderService_GeneratePurchaseOrderAsync_CreatesOrderWithPreferredCost()
    {
        var medRepo = new Mock<IMedicineRepository>();
        var poRepo = new Mock<IPurchaseOrderRepository>();
        var supRepo = new Mock<IRepository<Supplier>>();

        poRepo.Setup(r => r.HasActivePurchaseOrderForMedicineAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        medRepo.Setup(r => r.GetByIdWithDetailsAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(new Medicine
        {
            Id = 1,
            Name = "Metformin",
            Sku = "MET-850",
            UnitPrice = 10m,
            MedicineSuppliers = [new MedicineSupplier { MedicineId = 1, SupplierId = 2, UnitSupplyPrice = 6m }]
        });
        supRepo.Setup(r => r.GetByIdAsync(2, It.IsAny<CancellationToken>()))
               .ReturnsAsync(new Supplier { Id = 2, Name = "GlobalHealth", LeadTimeDays = 4 });

        var svc = new ReorderService(
            medRepo.Object, poRepo.Object, supRepo.Object,
            Mock.Of<IBatchRepository>(), Mock.Of<IRepository<StockMovement>>(), CreateImmediateUnitOfWorkMock().Object);

        var po = await svc.GeneratePurchaseOrderAsync(1, 2, 40, "admin");

        Assert.Equal(240m, po.TotalAmount);
        Assert.Equal(PurchaseOrderStatus.PendingApproval, po.Status);
        poRepo.Verify(r => r.AddAsync(po, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ReportService_GetExpiryReportAsync_MapsExpiryBucketsCorrectly()
    {
        var batchRepo = new Mock<IBatchRepository>();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        batchRepo.Setup(r => r.GetBatchesExpiringUpToAsync(It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(new[]
                 {
                     new Batch { Id = 1, MedicineId = 1, BatchNumber = "EXP", ExpiryDate = today.AddDays(-2), AvailableQuantity = 5, Medicine = new Medicine { Name = "MedA" }, Supplier = new Supplier { Name = "SupA" } },
                     new Batch { Id = 2, MedicineId = 1, BatchNumber = "SOON", ExpiryDate = today.AddDays(4), AvailableQuantity = 8, Medicine = new Medicine { Name = "MedA" }, Supplier = new Supplier { Name = "SupA" } }
                 });

        var svc = new ReportService(
            Mock.Of<IMedicineRepository>(), batchRepo.Object,
            Mock.Of<IPurchaseOrderRepository>(), Mock.Of<ISaleRepository>());

        var report = await svc.GetExpiryReportAsync(30);

        Assert.Equal(2, report.Count);
        Assert.Equal(ExpiryBucket.Expired, report[0].Bucket);
        Assert.Equal(ExpiryBucket.Within7Days, report[1].Bucket);
    }
}
