using KpiSystem.Domain;
using KpiSystem.Ingestion;
using KpiSystem.Storage;
using Npgsql;

namespace KpiSystem.IntegrationTests;

[Collection("Postgres")]
public sealed class FactoryFloorSimulatorTests : IAsyncLifetime
{
    private const int WorkersCount = 20;
    private const int PalletsCount = 500;
    private const decimal PlannedQtyPerPallet = 10m;
    private const decimal UnitCost = 210.00m;
    private const decimal SalePrice = 349.00m;

    private readonly PostgresTestFixture _fixture;

    public FactoryFloorSimulatorTests(PostgresTestFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync() => _fixture.ResetToSeedAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task SimulateFactoryFloor_20Workers_500Pallets_RamMatchesPostgresWithZeroDuplicates()
    {
        await SeedSimulatorDataAsync();

        var repository = new PostgresKpiRepository(_fixture.ConnectionString);
        var cache = new ShiftBoardCache(1);
        var engine = new KpiEngineService(repository, cache);
        var activeShift = await engine.WarmUpAsync();

        var paceLimiter = new SlidingWindowPaceLimiter(new PaceLimiterOptions(
            TimeSpan.Zero,
            10000,
            TimeSpan.FromMinutes(1)));
        var ingestion = new ScanIngestionService(engine, paceLimiter);

        var workers = Enumerable.Range(1, WorkersCount)
            .Select(index => $"SIM-EMP-{index:00}")
            .ToArray();

        var pallets = Enumerable.Range(1, PalletsCount)
            .Select(index => $"SIM-PLT-{index:0000}")
            .ToArray();

        var pcbOutcomes = await RunStageConcurrentlyAsync(
            WorkersCount,
            PalletsCount,
            palletIndex =>
            {
                var badge = workers[(palletIndex - 1) % WorkersCount];
                var qr = pallets[palletIndex - 1];
                var defectQty = palletIndex % 5 == 0 ? 1m : 0m;
                return ingestion.IngestPalletScanAsync(new PalletScanCommand(badge, "OP-PCB", qr, defectQty));
            });

        Assert.Equal(PalletsCount, pcbOutcomes.Count);
        Assert.All(pcbOutcomes, outcome => Assert.True(outcome.Success, outcome.ErrorMessage));

        var duplicateTasks = Enumerable.Range(1, 50)
            .Select(index =>
            {
                var badge = workers[(index + 3) % WorkersCount];
                var qr = pallets[index - 1];
                return ingestion.IngestPalletScanAsync(new PalletScanCommand(badge, "OP-PCB", qr));
            })
            .ToArray();
        var duplicateOutcomes = await Task.WhenAll(duplicateTasks);

        Assert.Equal(50, duplicateOutcomes.Length);
        Assert.All(duplicateOutcomes, outcome =>
        {
            Assert.False(outcome.Success);
            Assert.Equal("DUPLICATE_SCAN", outcome.ErrorCode);
        });

        var coolOutcomes = await RunStageConcurrentlyAsync(
            WorkersCount,
            PalletsCount,
            palletIndex =>
            {
                var badge = workers[(palletIndex - 1 + 3) % WorkersCount];
                var qr = pallets[palletIndex - 1];
                return ingestion.IngestPalletScanAsync(new PalletScanCommand(badge, "OP-COOL", qr));
            });

        Assert.Equal(PalletsCount, coolOutcomes.Count);
        Assert.All(coolOutcomes, outcome => Assert.True(outcome.Success, outcome.ErrorMessage));

        var flashOutcomes = await RunStageConcurrentlyAsync(
            WorkersCount,
            PalletsCount,
            palletIndex =>
            {
                var badge = workers[(palletIndex - 1 + 5) % WorkersCount];
                var qr = pallets[palletIndex - 1];
                return ingestion.IngestPalletScanAsync(new PalletScanCommand(badge, "OP-FLASH", qr));
            });

        Assert.Equal(PalletsCount, flashOutcomes.Count);
        Assert.All(flashOutcomes, outcome => Assert.True(outcome.Success, outcome.ErrorMessage));

        var packOutcomes = await RunStageConcurrentlyAsync(
            WorkersCount,
            PalletsCount,
            palletIndex =>
            {
                var badge = workers[(palletIndex - 1 + 7) % WorkersCount];
                var qr = pallets[palletIndex - 1];
                return ingestion.IngestPalletScanAsync(new PalletScanCommand(badge, "OP-PACK", qr));
            });

        Assert.Equal(PalletsCount, packOutcomes.Count);
        Assert.All(packOutcomes, outcome => Assert.True(outcome.Success, outcome.ErrorMessage));

        var soldOutcomes = await RunStageConcurrentlyAsync(
            WorkersCount,
            PalletsCount,
            palletIndex =>
            {
                var badge = workers[(palletIndex - 1 + 13) % WorkersCount];
                var qr = pallets[palletIndex - 1];
                return ingestion.IngestPalletScanAsync(new PalletScanCommand(badge, "OP-SOLD", qr));
            });

        Assert.Equal(PalletsCount, soldOutcomes.Count);
        Assert.All(soldOutcomes, outcome =>
        {
            Assert.True(outcome.Success, outcome.ErrorMessage);
            Assert.NotNull(outcome.Sale);
        });

        var dbRows = await repository.GetShiftAggregatesAsync(activeShift.Id);
        var ramSnapshot = cache.GetBoardSnapshot();

        AssertSnapshotsMatchExactly(dbRows, ramSnapshot);

        var operations = await repository.GetOperationsAsync();
        var opByCode = operations.ToDictionary(operation => operation.Code, StringComparer.OrdinalIgnoreCase);

        AssertOperationTotals(dbRows, opByCode["OP-PCB"].Id, PalletsCount, 4900m, 100m);
        AssertOperationTotals(dbRows, opByCode["OP-COOL"].Id, PalletsCount, 4900m, 0m);
        AssertOperationTotals(dbRows, opByCode["OP-FLASH"].Id, PalletsCount, 4900m, 0m);
        AssertOperationTotals(dbRows, opByCode["OP-PACK"].Id, PalletsCount, 4900m, 0m);
        AssertOperationTotals(dbRows, opByCode["OP-SOLD"].Id, PalletsCount, 4900m, 0m);

        var salesSummary = await repository.GetSalesSummaryAsync(activeShift.Id);
        Assert.Equal(PalletsCount, salesSummary.SoldPallets);
        Assert.Equal(4900m, salesSummary.TotalUnitsSold);
        Assert.Equal(4900m * SalePrice, salesSummary.TotalRevenue);
        Assert.Equal(4900m * (SalePrice - UnitCost), salesSummary.TotalProfit);

        var freshCache = new ShiftBoardCache(99);
        var freshEngine = new KpiEngineService(repository, freshCache);
        await freshEngine.WarmUpAsync();
        AssertSnapshotsMatchExactly(dbRows, freshCache.GetBoardSnapshot());
    }

    private static async Task<IReadOnlyList<ScanOutcome>> RunStageConcurrentlyAsync(
        int workersCount,
        int palletsCount,
        Func<int, Task<ScanOutcome>> executeScan)
    {
        var buckets = Enumerable.Range(0, workersCount)
            .Select(workerSlot => Enumerable.Range(1, palletsCount)
                .Where(palletIndex => (palletIndex - 1) % workersCount == workerSlot)
                .ToArray())
            .ToArray();

        var workerTasks = buckets.Select(async assignedPallets =>
        {
            var outcomes = new List<ScanOutcome>(assignedPallets.Length);
            foreach (var palletIndex in assignedPallets)
            {
                outcomes.Add(await executeScan(palletIndex));
            }

            return outcomes;
        });

        var results = await Task.WhenAll(workerTasks);
        return results.SelectMany(items => items).ToList();
    }

    private static void AssertSnapshotsMatchExactly(
        IReadOnlyList<ShiftBoardRow> dbRows,
        IReadOnlyDictionary<int, IReadOnlyDictionary<int, OperationStats>> ramSnapshot)
    {
        var ramRows = ramSnapshot
            .SelectMany(employeeEntry => employeeEntry.Value.Select(operationEntry => new
            {
                EmployeeId = employeeEntry.Key,
                OperationId = operationEntry.Key,
                Stats = operationEntry.Value
            }))
            .ToDictionary(item => (item.EmployeeId, item.OperationId), item => item.Stats);

        Assert.Equal(dbRows.Count, ramRows.Count);

        foreach (var dbRow in dbRows)
        {
            Assert.True(
                ramRows.TryGetValue((dbRow.EmployeeId, dbRow.OperationId), out var ramStats),
                $"Missing ({dbRow.EmployeeId}, {dbRow.OperationId}) in RAM cache.");

            Assert.Equal(dbRow.GoodQty, ramStats!.GoodQty);
            Assert.Equal(dbRow.DefectQty, ramStats.DefectQty);
            Assert.Equal(dbRow.PalletsCount, ramStats.PalletsCount);
        }
    }

    private static void AssertOperationTotals(
        IReadOnlyList<ShiftBoardRow> dbRows,
        int operationId,
        int expectedPallets,
        decimal expectedGoodQty,
        decimal expectedDefectQty)
    {
        var rowsForOperation = dbRows.Where(row => row.OperationId == operationId).ToList();
        Assert.Equal(expectedPallets, rowsForOperation.Sum(row => row.PalletsCount));
        Assert.Equal(expectedGoodQty, rowsForOperation.Sum(row => row.GoodQty));
        Assert.Equal(expectedDefectQty, rowsForOperation.Sum(row => row.DefectQty));
    }

    private async Task SeedSimulatorDataAsync()
    {
        const string sql = """
            INSERT INTO employees (full_name, badge_code, default_shift_id, role_title)
            SELECT
                'Симулятор Робітник ' || LPAD(worker_number::text, 2, '0'),
                'SIM-EMP-' || LPAD(worker_number::text, 2, '0'),
                1,
                'Універсальний оператор'
            FROM generate_series(1, @WorkersCount) AS worker_number;

            INSERT INTO pallets (qr_code, product_id, planned_qty, status)
            SELECT
                'SIM-PLT-' || LPAD(pallet_number::text, 4, '0'),
                1,
                @PlannedQty,
                'in_production'
            FROM generate_series(1, @PalletsCount) AS pallet_number;
            """;

        await using var connection = new NpgsqlConnection(_fixture.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("WorkersCount", WorkersCount);
        command.Parameters.AddWithValue("PalletsCount", PalletsCount);
        command.Parameters.AddWithValue("PlannedQty", PlannedQtyPerPallet);
        await command.ExecuteNonQueryAsync();
    }
}
