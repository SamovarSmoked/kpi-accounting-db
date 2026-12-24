using System.Net;
using System.Net.Http.Json;
using KpiSystem.Api;
using KpiSystem.Domain;
using KpiSystem.Domain.Policies;
using KpiSystem.Storage;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace KpiSystem.IntegrationTests;

[Collection("Postgres")]
public sealed class PolicyAndOperationsIntegrationTests : IAsyncLifetime
{
    private const string SupervisorPin = "1234";
    private const string AdminPin = "9999";

    private readonly PostgresTestFixture _fixture;
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    public PolicyAndOperationsIntegrationTests(PostgresTestFixture fixture)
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
                builder.UseSetting("FactoryProfile:Preset", "LongBatchAssembly");
                builder.UseSetting("PaceLimiter:MinimumIntervalSeconds", "0");
                builder.UseSetting("PaceLimiter:MaxScansPerWindow", "200");
                builder.UseSetting("PaceLimiter:WindowSeconds", "60");
                builder.UseSetting("SupervisorAuth:Pin", SupervisorPin);
                builder.UseSetting("AdminAuth:Pin", AdminPin);
                builder.UseSetting("SupervisorAuth:Required", "true");
                builder.UseSetting("KioskAuth:RequireQrToken", "true");
            });

        _client = _factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task FactoryProfileEndpoint_ReturnsLongBatchAssemblyPreset()
    {
        var profile = await _client.GetFromJsonAsync<FactoryProfile>("/api/factory/profile");
        Assert.NotNull(profile);
        Assert.Equal("LongBatchAssembly", profile!.PresetName);
        Assert.True(profile.EnableRework);
        Assert.True(profile.AllowPartialPalletScans);
        Assert.True(profile.EnablePersonalCheckIn);
        Assert.True(profile.EnableShopDowntime);
        Assert.True(profile.EnableScanReversal);
    }

    [Fact]
    public async Task ReverseScan_ClearsBoard_AndAllowsRescan()
    {
        var token1 = await GetEmployeeQrTokenAsync("EMP-101");
        var token2 = await GetEmployeeQrTokenAsync("EMP-102");

        var firstScan = await _client.PostAsJsonAsync(
            "/api/scans",
            new ScanHttpRequest(token1, "OP-PCB", "PLT-GPU-0001", DefectQty: 2m));
        Assert.Equal(HttpStatusCode.OK, firstScan.StatusCode);

        var recentScans = await SendSupervisorGetAsync<List<RecentScanEventDto>>("/api/scans/recent?limit=10");
        Assert.Single(recentScans);
        var originalScanId = recentScans[0].Id;
        Assert.Equal("scan", recentScans[0].EventType);
        Assert.False(recentScans[0].IsReversed);

        using var reverseRequest = new HttpRequestMessage(HttpMethod.Post, $"/api/scans/{originalScanId}/reverse")
        {
            Content = JsonContent.Create(new ReverseScanRequest("WRONG_PALLET", "SUP-01"))
        };
        reverseRequest.Headers.Add("X-Supervisor-Pin", SupervisorPin);
        var reverseResponse = await _client.SendAsync(reverseRequest);
        Assert.Equal(HttpStatusCode.OK, reverseResponse.StatusCode);
        var reverseResult = await reverseResponse.Content.ReadFromJsonAsync<ReverseScanResult>();
        Assert.NotNull(reverseResult);
        Assert.True(reverseResult!.Success);

        var boardAfterReverse = await _client.GetFromJsonAsync<ShiftBoardResponse>("/api/board");
        Assert.Empty(boardAfterReverse!.Rows);

        var rescanResponse = await _client.PostAsJsonAsync(
            "/api/scans",
            new ScanHttpRequest(token2, "OP-PCB", "PLT-GPU-0001", DefectQty: 0m));
        Assert.Equal(HttpStatusCode.OK, rescanResponse.StatusCode);

        var scansAfterRescan = await SendSupervisorGetAsync<List<RecentScanEventDto>>("/api/scans/recent?limit=10");
        Assert.Contains(scansAfterRescan, item => item.EventType == "rescan" && item.PalletQrCode == "PLT-GPU-0001");
        Assert.Contains(scansAfterRescan, item => item.Id == originalScanId && item.IsReversed);

        var boardAfterRescan = await _client.GetFromJsonAsync<ShiftBoardResponse>("/api/board");
        Assert.Single(boardAfterRescan!.Rows);
        Assert.Equal("EMP-102", boardAfterRescan.Rows[0].BadgeCode);
        Assert.Equal(20m, boardAfterRescan.Rows[0].GoodQty);
    }

    [Fact]
    public async Task Attendance_CheckInAndCheckOut_AreRecordedForActiveShift()
    {
        var token = await GetEmployeeQrTokenAsync("EMP-101");

        var checkInResponse = await _client.PostAsJsonAsync("/api/attendance/check-in", new AttendanceBadgeRequest(token));
        Assert.Equal(HttpStatusCode.OK, checkInResponse.StatusCode);
        var checkedIn = await checkInResponse.Content.ReadFromJsonAsync<EmployeeShiftAttendance>();
        Assert.NotNull(checkedIn);
        Assert.Null(checkedIn!.CheckedOutAt);

        var checkOutResponse = await _client.PostAsJsonAsync("/api/attendance/check-out", new AttendanceBadgeRequest(token));
        Assert.Equal(HttpStatusCode.OK, checkOutResponse.StatusCode);
        var checkedOut = await checkOutResponse.Content.ReadFromJsonAsync<EmployeeShiftAttendance>();
        Assert.NotNull(checkedOut);
        Assert.NotNull(checkedOut!.CheckedOutAt);

        var shiftAttendance = await SendSupervisorGetAsync<List<EmployeeShiftAttendance>>("/api/attendance/shift");
        Assert.Single(shiftAttendance);
        Assert.NotNull(shiftAttendance[0].CheckedOutAt);
    }

    [Fact]
    public async Task Downtime_StartAndStop_UpdateActiveAndShiftLists()
    {
        using var startRequest = new HttpRequestMessage(HttpMethod.Post, "/api/downtime/start")
        {
            Content = JsonContent.Create(new StartDowntimeRequest(null, "POWER_OUTAGE", "Збій живлення на лінії", "SUP-01"))
        };
        startRequest.Headers.Add("X-Supervisor-Pin", SupervisorPin);
        var startResponse = await _client.SendAsync(startRequest);
        Assert.Equal(HttpStatusCode.Created, startResponse.StatusCode);
        var started = await startResponse.Content.ReadFromJsonAsync<ShopDowntimeLog>();
        Assert.NotNull(started);
        Assert.Equal("active", started!.Status);

        var activeList = await _client.GetFromJsonAsync<List<ShopDowntimeLog>>("/api/downtime/active");
        Assert.Single(activeList!);

        using var stopRequest = new HttpRequestMessage(HttpMethod.Post, $"/api/downtime/{started.Id}/stop")
        {
            Content = JsonContent.Create(new StopDowntimeRequest("SUP-01"))
        };
        stopRequest.Headers.Add("X-Supervisor-Pin", SupervisorPin);
        var stopResponse = await _client.SendAsync(stopRequest);
        Assert.Equal(HttpStatusCode.OK, stopResponse.StatusCode);
        var stopped = await stopResponse.Content.ReadFromJsonAsync<ShopDowntimeLog>();
        Assert.NotNull(stopped);
        Assert.Equal("resolved", stopped!.Status);
        Assert.NotNull(stopped.EndedAt);

        var activeAfterStop = await _client.GetFromJsonAsync<List<ShopDowntimeLog>>("/api/downtime/active");
        Assert.Empty(activeAfterStop!);

        var shiftLogs = await SendSupervisorGetAsync<List<ShopDowntimeLog>>("/api/downtime/shift");
        Assert.Single(shiftLogs);
    }

    [Fact]
    public async Task ReworkQueue_RepairRestoresPalletAvailableQty()
    {
        var token = await GetEmployeeQrTokenAsync("EMP-101");

        var scanResponse = await _client.PostAsJsonAsync(
            "/api/scans",
            new ScanHttpRequest(token, "OP-PCB", "PLT-GPU-0001", DefectQty: 3m, DefectReasonCode: "SOLDER_BRIDGE"));
        Assert.Equal(HttpStatusCode.OK, scanResponse.StatusCode);

        var palletsBefore = await _client.GetFromJsonAsync<List<Pallet>>("/api/pallets");
        var palletBefore = palletsBefore!.Single(item => item.QrCode == "PLT-GPU-0001");
        Assert.Equal(17m, palletBefore.AvailableQty);

        var pendingRework = await SendSupervisorGetAsync<List<ReworkQueueItem>>("/api/rework/queue?status=pending");
        Assert.Single(pendingRework);
        Assert.Equal(3m, pendingRework[0].Qty);
        Assert.Equal("SOLDER_BRIDGE", pendingRework[0].DefectReasonCode);

        using var resolveRequest = new HttpRequestMessage(HttpMethod.Post, $"/api/rework/{pendingRework[0].Id}/resolve")
        {
            Content = JsonContent.Create(new ResolveReworkRequest(true, "SUP-01"))
        };
        resolveRequest.Headers.Add("X-Supervisor-Pin", SupervisorPin);
        var resolveResponse = await _client.SendAsync(resolveRequest);
        Assert.Equal(HttpStatusCode.OK, resolveResponse.StatusCode);
        var resolution = await resolveResponse.Content.ReadFromJsonAsync<ReworkResolutionResult>();
        Assert.NotNull(resolution);
        Assert.True(resolution!.Success);
        Assert.Equal("reworked", resolution.Item!.Status);
        Assert.NotNull(resolution.ReturnScanEventId);

        var palletsAfter = await _client.GetFromJsonAsync<List<Pallet>>("/api/pallets");
        var palletAfter = palletsAfter!.Single(item => item.QrCode == "PLT-GPU-0001");
        Assert.Equal(20m, palletAfter.AvailableQty);
    }

    private async Task<T> SendSupervisorGetAsync<T>(string url)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add("X-Supervisor-Pin", SupervisorPin);
        var response = await _client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        var value = await response.Content.ReadFromJsonAsync<T>();
        return value!;
    }

    private async Task<string> GetEmployeeQrTokenAsync(string badgeCode)
    {
        var employees = await SendSupervisorGetAsync<List<Employee>>("/api/supervisor/employees");
        return employees.Single(item => item.BadgeCode == badgeCode).QrToken;
    }
}
