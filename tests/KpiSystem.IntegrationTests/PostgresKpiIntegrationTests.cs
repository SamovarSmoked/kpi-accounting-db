using KpiSystem.Storage;

namespace KpiSystem.IntegrationTests;

[Collection("Postgres")]
public sealed class PostgresKpiIntegrationTests : IAsyncLifetime
{
    private readonly PostgresTestFixture _fixture;
    private readonly PostgresKpiRepository _repository;
    private readonly ShiftBoardCache _cache;
    private readonly KpiEngineService _engine;

    public PostgresKpiIntegrationTests(PostgresTestFixture fixture)
    {
        _fixture = fixture;
        _repository = new PostgresKpiRepository(fixture.ConnectionString);
        _cache = new ShiftBoardCache(1);
        _engine = new KpiEngineService(_repository, _cache);
    }

    public async Task InitializeAsync()
    {
        await _fixture.ResetToSeedAsync();
        await _engine.WarmUpAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task DuplicatePalletScan_IsBlockedByUniqueIndex_AndDoesNotMutateCache()
    {
        var firstScanOutcome = await _engine.RecordPalletScanAsync("EMP-101", "OP-PCB", "PLT-GPU-0001");
        var secondScanOutcome = await _engine.RecordPalletScanAsync("EMP-102", "OP-PCB", "PLT-GPU-0001");

        Assert.True(firstScanOutcome.Success);
        Assert.NotNull(firstScanOutcome.UpdatedStats);
        Assert.Equal(20m, firstScanOutcome.UpdatedStats!.GoodQty);

        Assert.False(secondScanOutcome.Success);
        Assert.Equal("DUPLICATE_SCAN", secondScanOutcome.ErrorCode);
        Assert.Empty(_cache.GetEmployeeStats(2));
        Assert.Equal(1, _cache.GetEmployeeStats(1)[1].PalletsCount);
    }

    [Fact]
    public async Task FinalSale_RequiresPackedStatus_AndRecordsRevenueAndProfitInSalesLedger()
    {
        var prematureSale = await _engine.RecordPalletScanAsync("EMP-108", "OP-SOLD", "PLT-GPU-0001");
        Assert.False(prematureSale.Success);
        Assert.Equal("NOT_PACKED", prematureSale.ErrorCode);

        var packingOutcome = await _engine.RecordPalletScanAsync("EMP-107", "OP-PACK", "PLT-GPU-0001");
        Assert.True(packingOutcome.Success);

        var packedPallet = await _repository.GetPalletByQrAsync("PLT-GPU-0001");
        Assert.Equal("packed", packedPallet!.Status);

        var saleOutcome = await _engine.RecordPalletScanAsync("EMP-108", "OP-SOLD", "PLT-GPU-0001");
        Assert.True(saleOutcome.Success);
        Assert.NotNull(saleOutcome.Sale);
        Assert.Equal(20m, saleOutcome.Sale!.SoldQty);
        Assert.Equal(6980.00m, saleOutcome.Sale.Revenue);
        Assert.Equal(2780.00m, saleOutcome.Sale.Profit);

        var soldPallet = await _repository.GetPalletByQrAsync("PLT-GPU-0001");
        Assert.Equal("sold", soldPallet!.Status);

        var summary = await _repository.GetSalesSummaryAsync(1);
        Assert.Equal(1, summary.SoldPallets);
        Assert.Equal(20m, summary.TotalUnitsSold);
        Assert.Equal(6980.00m, summary.TotalRevenue);
        Assert.Equal(2780.00m, summary.TotalProfit);
    }

    [Fact]
    public async Task WarmUpFromDatabase_RestoresNestedHashTable_AfterRestart()
    {
        await _engine.RecordPalletScanAsync("EMP-101", "OP-PCB", "PLT-GPU-0001", defectQty: 2m);
        await _engine.RecordPalletScanAsync("EMP-101", "OP-PCB", "PLT-GPU-0002", defectQty: 0m);
        await _engine.RecordPalletScanAsync("EMP-103", "OP-COOL", "PLT-GPU-0011");

        var freshCache = new ShiftBoardCache(99);
        var freshEngine = new KpiEngineService(_repository, freshCache);

        var activeShift = await freshEngine.WarmUpAsync();

        Assert.Equal(1, activeShift.Id);
        Assert.Equal(1, freshCache.ActiveShiftId);

        var firstEmployeeStats = freshCache.GetEmployeeStats(1)[1];
        Assert.Equal(38m, firstEmployeeStats.GoodQty);
        Assert.Equal(2m, firstEmployeeStats.DefectQty);
        Assert.Equal(2, firstEmployeeStats.PalletsCount);

        var thirdEmployeeStats = freshCache.GetEmployeeStats(3)[2];
        Assert.Equal(15m, thirdEmployeeStats.GoodQty);
        Assert.Equal(1, thirdEmployeeStats.PalletsCount);
    }

    [Fact]
    public async Task AddOperationAndEmployeeOnTheFly_CanImmediatelyRecordScans()
    {
        var activeShift = await _repository.GetActiveShiftAsync();
        var addedEmployee = await _repository.AddEmployeeAsync("EMP-999", "Тестовий Оператор", activeShift.Id);
        var addedOperation = await _repository.AddOperationAsync("OP-BURN", "Термопрогін", 30m, 1.25m);

        var outcome = await _engine.RecordPalletScanAsync(addedEmployee.BadgeCode, addedOperation.Code, "PLT-GPU-0021");

        Assert.True(outcome.Success);
        Assert.NotNull(outcome.Kpi);
        Assert.Equal(10m, outcome.UpdatedStats!.GoodQty);
        Assert.Equal(1.0000m, outcome.Kpi!.QualityFactor);

        var expectedHours = Math.Max(1m, (decimal)(outcome.UpdatedStats.LastScanAt - activeShift.StartedAt).TotalHours);
        var expectedKpi = KpiSystem.Domain.KpiCalculator.Calculate(outcome.UpdatedStats, addedOperation, expectedHours);
        Assert.Equal(expectedKpi.Score, outcome.Kpi.Score);
    }

    [Fact]
    public async Task SwitchToNextShift_ClearsCacheAndActivatesShift2()
    {
        await _engine.RecordPalletScanAsync("EMP-101", "OP-PCB", "PLT-GPU-0001");
        Assert.NotEmpty(_cache.GetBoardSnapshot());

        var nextShift = await _engine.SwitchToNextShiftAsync();

        Assert.Equal(2, nextShift.Id);
        Assert.True(nextShift.IsActive);
        Assert.Equal(2, _cache.ActiveShiftId);
        Assert.Empty(_cache.GetBoardSnapshot());

        var shift2Scan = await _engine.RecordPalletScanAsync("EMP-201", "OP-PCB", "PLT-GPU-0002");
        Assert.True(shift2Scan.Success);
        Assert.Single(_cache.GetBoardSnapshot());
    }

    [Fact]
    public async Task UpdateProductPrice_AffectsSubsequentSalesOnly()
    {
        await _engine.RecordPalletScanAsync("EMP-107", "OP-PACK", "PLT-GPU-0001");
        var firstSale = await _engine.RecordPalletScanAsync("EMP-108", "OP-SOLD", "PLT-GPU-0001");
        Assert.Equal(349.00m, firstSale.Sale!.UnitPrice);

        var updatedProduct = await _repository.UpdateProductPriceAsync("GPU-RX-600", 399.00m);
        Assert.NotNull(updatedProduct);
        Assert.Equal(399.00m, updatedProduct!.SalePrice);

        await _engine.RecordPalletScanAsync("EMP-107", "OP-PACK", "PLT-GPU-0002");
        var secondSale = await _engine.RecordPalletScanAsync("EMP-108", "OP-SOLD", "PLT-GPU-0002");
        Assert.Equal(399.00m, secondSale.Sale!.UnitPrice);
        Assert.Equal(7980.00m, secondSale.Sale.Revenue);
        Assert.Equal(3780.00m, secondSale.Sale.Profit);
    }
}
