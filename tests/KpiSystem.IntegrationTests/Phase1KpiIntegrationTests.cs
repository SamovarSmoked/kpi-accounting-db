using KpiSystem.Domain;
using KpiSystem.Storage;
using Npgsql;

namespace KpiSystem.IntegrationTests;

[Collection("Postgres")]
public sealed class Phase1KpiIntegrationTests : IAsyncLifetime
{
    private readonly PostgresTestFixture _fixture;
    private readonly PostgresKpiRepository _repository;
    private readonly ShiftBoardCache _cache;
    private readonly KpiEngineService _engine;

    public Phase1KpiIntegrationTests(PostgresTestFixture fixture)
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
    public async Task RecordScan_PersistsOperationVersion_InScanEvents()
    {
        var outcome = await _engine.RecordPalletScanAsync("EMP-101", "OP-PCB", "PLT-GPU-0001");
        Assert.True(outcome.Success);

        await using var connection = new NpgsqlConnection(_fixture.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT operation_version FROM scan_events LIMIT 1;", connection);
        var version = Convert.ToInt32(await command.ExecuteScalarAsync());
        Assert.Equal(1, version);
    }

    [Fact]
    public async Task AuxiliaryTasks_SupportMicroTaskSessionTimeBoxAndApproval()
    {
        var employee = await _repository.GetEmployeeByBadgeAsync("EMP-101");
        var trayTask = await _repository.GetAuxiliaryTaskByCodeAsync("AUX-TRAY");
        var cleanTask = await _repository.GetAuxiliaryTaskByCodeAsync("AUX-CLEAN");
        Assert.NotNull(employee);
        Assert.NotNull(trayTask);
        Assert.NotNull(cleanTask);

        var policy = new FixedMinutesTimeBoxPolicy(60m);
        var now = DateTimeOffset.UtcNow;

        var firstStatus = EarnedHoursCalculator.DetermineAuxiliaryStatus(trayTask!, 0m, trayTask!.FixedMinutes, 8m, policy);
        var firstLog = await _repository.RecordMicroTaskLogAsync(1, employee!.Id, trayTask.Id, now, trayTask.FixedMinutes, firstStatus);
        Assert.Equal("auto_approved", firstLog.Status);

        var session = await _repository.StartAuxiliarySessionAsync(1, employee.Id, cleanTask!.Id, now);
        Assert.Equal("in_progress", session.Status);

        var prematureApprove = await _repository.UpdateAuxiliaryLogStatusAsync(session.Id, "approved", "SUP-01");
        Assert.Null(prematureApprove);

        var sessionStatus = EarnedHoursCalculator.DetermineAuxiliaryStatus(cleanTask, trayTask.FixedMinutes, 55m, 8m, policy);
        Assert.Equal("pending_approval", sessionStatus);

        var completed = await _repository.CompleteAuxiliarySessionAsync(session.Id, now.AddMinutes(55), 55m, sessionStatus);
        Assert.NotNull(completed);
        Assert.Equal("pending_approval", completed!.Status);

        var approved = await _repository.UpdateAuxiliaryLogStatusAsync(completed.Id, "approved", "SUP-01");
        Assert.NotNull(approved);
        Assert.Equal("approved", approved!.Status);
        Assert.Equal("SUP-01", approved.ApprovedBy);
    }
}
