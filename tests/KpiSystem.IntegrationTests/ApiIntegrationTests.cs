using System.Net;
using System.Net.Http.Json;
using KpiSystem.Api;
using KpiSystem.Domain;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace KpiSystem.IntegrationTests;

[Collection("Postgres")]
public sealed class ApiIntegrationTests : IAsyncLifetime
{
    private readonly PostgresTestFixture _fixture;
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    public ApiIntegrationTests(PostgresTestFixture fixture)
    {
        _fixture = fixture;
    }

    public async Task InitializeAsync()
    {
        await _fixture.ResetToSeedAsync();
        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseSetting("KPI_DB_CONNECTION", _fixture.ConnectionString);
                builder.UseSetting("ConnectionStrings:Postgres", _fixture.ConnectionString);
                builder.UseSetting("PaceLimiter:MinimumIntervalSeconds", "5");
                builder.UseSetting("PaceLimiter:MaxScansPerWindow", "20");
                builder.UseSetting("PaceLimiter:WindowSeconds", "60");
            });

        _client = _factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task HealthAndBoardEndpoints_ReturnActiveShiftAndEmptyBoardInitially()
    {
        var healthResponse = await _client.GetAsync("/api/health");
        Assert.Equal(HttpStatusCode.OK, healthResponse.StatusCode);

        var board = await _client.GetFromJsonAsync<ShiftBoardResponse>("/api/board");
        Assert.NotNull(board);
        Assert.Equal(1, board!.ActiveShift.Id);
        Assert.Empty(board.Rows);
        Assert.Equal(0, board.SalesSummary.SoldPallets);
    }

    [Fact]
    public async Task PostScan_RecordsEventUpdatesBoard_AndRejectsDuplicateWith409()
    {
        var firstResponse = await _client.PostAsJsonAsync(
            "/api/scans",
            new ScanHttpRequest("EMP-101", "OP-PCB", "PLT-GPU-0001", DefectQty: 2m));

        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);
        var firstOutcome = await firstResponse.Content.ReadFromJsonAsync<ScanOutcome>();
        Assert.NotNull(firstOutcome);
        Assert.True(firstOutcome!.Success);
        Assert.Equal(18m, firstOutcome.UpdatedStats!.GoodQty);

        var duplicateResponse = await _client.PostAsJsonAsync(
            "/api/scans",
            new ScanHttpRequest("EMP-102", "OP-PCB", "PLT-GPU-0001"));

        Assert.Equal(HttpStatusCode.Conflict, duplicateResponse.StatusCode);
        var duplicateOutcome = await duplicateResponse.Content.ReadFromJsonAsync<ScanOutcome>();
        Assert.Equal("DUPLICATE_SCAN", duplicateOutcome!.ErrorCode);

        var board = await _client.GetFromJsonAsync<ShiftBoardResponse>("/api/board");
        Assert.Single(board!.Rows);
        Assert.Equal("EMP-101", board.Rows[0].BadgeCode);
        Assert.Equal(18m, board.Rows[0].GoodQty);
        Assert.Equal(2m, board.Rows[0].DefectQty);
    }

    [Fact]
    public async Task PostScan_EnforcesPaceLimiter_AndReturns429TooManyRequests()
    {
        var firstResponse = await _client.PostAsJsonAsync(
            "/api/scans",
            new ScanHttpRequest("EMP-101", "OP-PCB", "PLT-GPU-0001"));

        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);

        var secondResponse = await _client.PostAsJsonAsync(
            "/api/scans",
            new ScanHttpRequest("EMP-101", "OP-PCB", "PLT-GPU-0002"));

        Assert.Equal(HttpStatusCode.TooManyRequests, secondResponse.StatusCode);
        var rejectedOutcome = await secondResponse.Content.ReadFromJsonAsync<ScanOutcome>();
        Assert.False(rejectedOutcome!.Success);
        Assert.Equal("PACE_TOO_FAST", rejectedOutcome.ErrorCode);
    }

    [Fact]
    public async Task SwitchShiftEndpoint_ResetsBoardAndActivatesShift2()
    {
        var scanResponse = await _client.PostAsJsonAsync(
            "/api/scans",
            new ScanHttpRequest("EMP-101", "OP-PCB", "PLT-GPU-0001"));
        Assert.Equal(HttpStatusCode.OK, scanResponse.StatusCode);

        var switchResponse = await _client.PostAsync("/api/shifts/next", null);
        Assert.Equal(HttpStatusCode.OK, switchResponse.StatusCode);
        var nextShift = await switchResponse.Content.ReadFromJsonAsync<Shift>();
        Assert.NotNull(nextShift);
        Assert.Equal(2, nextShift!.Id);
        Assert.True(nextShift.IsActive);

        var board = await _client.GetFromJsonAsync<ShiftBoardResponse>("/api/board");
        Assert.Equal(2, board!.ActiveShift.Id);
        Assert.Empty(board.Rows);
    }
}
