using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using KpiSystem.Api;
using KpiSystem.Domain;
using KpiSystem.Domain.Policies;
using KpiSystem.Storage;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;

namespace KpiSystem.IntegrationTests;

[Collection("Postgres")]
public sealed class ShopFloorScenariosIntegrationTests : IAsyncLifetime
{
    private const string SupervisorPin = "1234";
    private const string AdminPin = "9999";

    private readonly PostgresTestFixture _fixture;
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    public ShopFloorScenariosIntegrationTests(PostgresTestFixture fixture)
    {
        _fixture = fixture;
    }

    public async Task InitializeAsync()
    {
        await _fixture.ResetToSeedAsync();
        _factory = CreateFactory("LongBatchAssembly");
        _client = _factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task ConcurrentDoubleScanRace_OnSamePalletAndOperation_AllowsStrictlyOneScan()
    {
        var badges = new[] { "EMP-101", "EMP-102", "EMP-103", "EMP-104", "EMP-105" };
        var tokens = new List<string>(badges.Length);
        foreach (var badge in badges)
        {
            tokens.Add(await GetEmployeeQrTokenAsync(_client, badge));
        }

        var startGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var tasks = tokens.Select(async token =>
        {
            await startGate.Task;
            return await _client.PostAsJsonAsync(
                "/api/scans",
                new ScanHttpRequest(token, "OP-PCB", "PLT-GPU-0001"));
        }).ToArray();

        startGate.SetResult();
        var responses = await Task.WhenAll(tasks);

        var okResponses = responses.Where(response => response.StatusCode == HttpStatusCode.OK).ToList();
        var conflictResponses = responses.Where(response => response.StatusCode == HttpStatusCode.Conflict).ToList();

        Assert.Single(okResponses);
        Assert.Equal(4, conflictResponses.Count);

        foreach (var conflict in conflictResponses)
        {
            var outcome = await conflict.Content.ReadFromJsonAsync<ScanOutcome>();
            Assert.NotNull(outcome);
            Assert.False(outcome!.Success);
            Assert.Equal("DUPLICATE_SCAN", outcome.ErrorCode);
        }

        var board = await _client.GetFromJsonAsync<ShiftBoardResponse>("/api/board");
        Assert.NotNull(board);
        Assert.Single(board!.Rows);
        Assert.Equal(20m, board.Rows[0].GoodQty);
        Assert.Equal(0m, board.Rows[0].DefectQty);
        Assert.Equal(1, board.Rows[0].PalletsCount);

        var scanCount = await ExecuteScalarAsync<long>(
            """
            SELECT COUNT(*)
            FROM scan_events se
            JOIN pallets p ON p.id = se.pallet_id
            JOIN operations op ON op.id = se.operation_id
            WHERE p.qr_code = 'PLT-GPU-0001'
              AND op.code = 'OP-PCB'
              AND se.event_type = 'scan';
            """);
        Assert.Equal(1L, scanCount);

        foreach (var response in responses)
        {
            response.Dispose();
        }
    }

    [Fact]
    public async Task HumanErrorReversalLifecycle_RestoresState_MatchesFreshWarmUp_AndProtectsSoldImmutability()
    {
        var token1 = await GetEmployeeQrTokenAsync(_client, "EMP-101");
        var token2 = await GetEmployeeQrTokenAsync(_client, "EMP-102");

        var initialScan = await _client.PostAsJsonAsync(
            "/api/scans",
            new ScanHttpRequest(token1, "OP-PCB", "PLT-GPU-0001", DefectQty: 2m));
        Assert.Equal(HttpStatusCode.OK, initialScan.StatusCode);

        var scansAfterFirst = await SendPinGetAsync<List<RecentScanEventDto>>(_client, "/api/scans/recent?limit=10", "X-Supervisor-Pin", SupervisorPin);
        Assert.Single(scansAfterFirst);
        var originalScanId = scansAfterFirst[0].Id;

        var firstReverse = await SendPinPostAsync(
            _client,
            $"/api/scans/{originalScanId}/reverse",
            new ReverseScanRequest("WRONG_PALLET", "SUP-001"),
            "X-Supervisor-Pin",
            SupervisorPin);
        Assert.Equal(HttpStatusCode.OK, firstReverse.StatusCode);

        var boardAfterReverse = await _client.GetFromJsonAsync<ShiftBoardResponse>("/api/board");
        Assert.Empty(boardAfterReverse!.Rows);

        var palletAfterReverse = await GetPalletAsync(_client, "PLT-GPU-0001");
        Assert.Equal("in_production", palletAfterReverse.Status);
        Assert.Equal(0, palletAfterReverse.LastCompletedOrder);
        Assert.Equal(20m, palletAfterReverse.AvailableQty);

        var secondReverse = await SendPinPostAsync(
            _client,
            $"/api/scans/{originalScanId}/reverse",
            new ReverseScanRequest("DUPLICATE_REVERSAL", "SUP-001"),
            "X-Supervisor-Pin",
            SupervisorPin);
        Assert.Equal(HttpStatusCode.Conflict, secondReverse.StatusCode);
        Assert.Equal("ALREADY_REVERSED", await ReadErrorCodeAsync(secondReverse));

        var rescanResponse = await _client.PostAsJsonAsync(
            "/api/scans",
            new ScanHttpRequest(token2, "OP-PCB", "PLT-GPU-0001", DefectQty: 0m));
        Assert.Equal(HttpStatusCode.OK, rescanResponse.StatusCode);

        var scansAfterRescan = await SendPinGetAsync<List<RecentScanEventDto>>(_client, "/api/scans/recent?limit=10", "X-Supervisor-Pin", SupervisorPin);
        Assert.Contains(scansAfterRescan, item => item.EventType == "rescan" && item.PalletQrCode == "PLT-GPU-0001");
        Assert.Contains(scansAfterRescan, item => item.Id == originalScanId && item.IsReversed);

        var boardAfterRescan = await _client.GetFromJsonAsync<ShiftBoardResponse>("/api/board");
        Assert.Single(boardAfterRescan!.Rows);
        Assert.Equal("EMP-102", boardAfterRescan.Rows[0].BadgeCode);
        Assert.Equal(20m, boardAfterRescan.Rows[0].GoodQty);
        Assert.Equal(1, boardAfterRescan.Rows[0].PalletsCount);

        var freshRepository = new PostgresKpiRepository(_fixture.ConnectionString);
        var freshCache = new ShiftBoardCache();
        var freshEngine = new KpiEngineService(freshRepository, freshCache);
        var warmedShift = await freshEngine.WarmUpAsync();
        Assert.Equal(boardAfterRescan.ActiveShift.Id, warmedShift.Id);

        var freshSnapshot = freshCache.GetBoardSnapshot();
        var expectedRow = boardAfterRescan.Rows[0];
        Assert.Single(freshSnapshot);
        Assert.True(freshSnapshot.ContainsKey(expectedRow.EmployeeId));
        var cachedStats = freshSnapshot[expectedRow.EmployeeId][expectedRow.OperationId];
        Assert.Equal(expectedRow.GoodQty, cachedStats.GoodQty);
        Assert.Equal(expectedRow.DefectQty, cachedStats.DefectQty);
        Assert.Equal(expectedRow.PalletsCount, cachedStats.PalletsCount);

        var coolResponse = await _client.PostAsJsonAsync(
            "/api/scans",
            new ScanHttpRequest(token2, "OP-COOL", "PLT-GPU-0001"));
        Assert.Equal(HttpStatusCode.OK, coolResponse.StatusCode);

        var flashResponse = await _client.PostAsJsonAsync(
            "/api/scans",
            new ScanHttpRequest(token2, "OP-FLASH", "PLT-GPU-0001"));
        Assert.Equal(HttpStatusCode.OK, flashResponse.StatusCode);

        var packResponse = await _client.PostAsJsonAsync(
            "/api/scans",
            new ScanHttpRequest(token2, "OP-PACK", "PLT-GPU-0001"));
        Assert.Equal(HttpStatusCode.OK, packResponse.StatusCode);

        var palletPacked = await GetPalletAsync(_client, "PLT-GPU-0001");
        Assert.Equal("packed", palletPacked.Status);

        var soldResponse = await _client.PostAsJsonAsync(
            "/api/scans",
            new ScanHttpRequest(token2, "OP-SOLD", "PLT-GPU-0001"));
        Assert.Equal(HttpStatusCode.OK, soldResponse.StatusCode);
        var soldOutcome = await soldResponse.Content.ReadFromJsonAsync<ScanOutcome>();
        Assert.NotNull(soldOutcome!.Sale);
        Assert.Equal(20m, soldOutcome.Sale!.SoldQty);

        var palletSold = await GetPalletAsync(_client, "PLT-GPU-0001");
        Assert.Equal("sold", palletSold.Status);

        var recentBeforeSoldReverse = await SendPinGetAsync<List<RecentScanEventDto>>(_client, "/api/scans/recent?limit=20", "X-Supervisor-Pin", SupervisorPin);
        var soldScan = recentBeforeSoldReverse.Single(item => item.OperationCode == "OP-SOLD" && item.PalletQrCode == "PLT-GPU-0001");

        var reverseSoldResponse = await SendPinPostAsync(
            _client,
            $"/api/scans/{soldScan.Id}/reverse",
            new ReverseScanRequest("POST_SALE_MISTAKE", "SUP-001"),
            "X-Supervisor-Pin",
            SupervisorPin);
        Assert.Equal(HttpStatusCode.Conflict, reverseSoldResponse.StatusCode);
        Assert.Equal("SALE_IMMUTABLE", await ReadErrorCodeAsync(reverseSoldResponse));

        var salesSummary = await _client.GetFromJsonAsync<SalesSummary>("/api/sales/summary?shiftId=1");
        Assert.Equal(1, salesSummary!.SoldPallets);
        Assert.Equal(20m, salesSummary.TotalUnitsSold);
    }

    [Fact]
    public async Task PartialBatchAcrossTwoWorkers_WithReworkReturnLoop_CompletesNextStageWithRepairedUnits()
    {
        var token1 = await GetEmployeeQrTokenAsync(_client, "EMP-101");
        var token2 = await GetEmployeeQrTokenAsync(_client, "EMP-102");
        var token3 = await GetEmployeeQrTokenAsync(_client, "EMP-103");

        var partialScan = await _client.PostAsJsonAsync(
            "/api/scans",
            new ScanHttpRequest(token1, "OP-PCB", "PLT-GPU-0001", DefectQty: 0m, GoodQty: 12m));
        Assert.Equal(HttpStatusCode.OK, partialScan.StatusCode);

        var palletAfterPartial = await GetPalletAsync(_client, "PLT-GPU-0001");
        Assert.Equal(8m, palletAfterPartial.AvailableQty);
        Assert.Equal(0, palletAfterPartial.LastCompletedOrder);
        Assert.Equal("in_production", palletAfterPartial.Status);

        var completingScan = await _client.PostAsJsonAsync(
            "/api/scans",
            new ScanHttpRequest(token2, "OP-PCB", "PLT-GPU-0001", DefectQty: 2m, GoodQty: 6m, DefectReasonCode: "SOLDER_DEFECT"));
        Assert.Equal(HttpStatusCode.OK, completingScan.StatusCode);

        var palletAfterComplete = await GetPalletAsync(_client, "PLT-GPU-0001");
        Assert.Equal(6m, palletAfterComplete.AvailableQty);
        Assert.Equal(10, palletAfterComplete.LastCompletedOrder);
        Assert.Equal("in_production", palletAfterComplete.Status);

        var pendingRework = await SendPinGetAsync<List<ReworkQueueItem>>(_client, "/api/rework/queue?status=pending", "X-Supervisor-Pin", SupervisorPin);
        Assert.Single(pendingRework);
        Assert.Equal(2m, pendingRework[0].Qty);

        var resolveResponse = await SendPinPostAsync(
            _client,
            $"/api/rework/{pendingRework[0].Id}/resolve",
            new ResolveReworkRequest(true, "SUP-001"),
            "X-Supervisor-Pin",
            SupervisorPin);
        Assert.Equal(HttpStatusCode.OK, resolveResponse.StatusCode);
        var resolution = await resolveResponse.Content.ReadFromJsonAsync<ReworkResolutionResult>();
        Assert.True(resolution!.Success);
        Assert.Equal("reworked", resolution.Item!.Status);
        Assert.NotNull(resolution.ReturnScanEventId);

        var palletAfterRework = await GetPalletAsync(_client, "PLT-GPU-0001");
        Assert.Equal(8m, palletAfterRework.AvailableQty);

        var coolScan = await _client.PostAsJsonAsync(
            "/api/scans",
            new ScanHttpRequest(token3, "OP-COOL", "PLT-GPU-0001", DefectQty: 0m, GoodQty: 8m));
        Assert.Equal(HttpStatusCode.OK, coolScan.StatusCode);

        var coolOutcome = await coolScan.Content.ReadFromJsonAsync<ScanOutcome>();
        Assert.Equal(8m, coolOutcome!.UpdatedStats!.GoodQty);

        var palletAfterCool = await GetPalletAsync(_client, "PLT-GPU-0001");
        Assert.Equal(8m, palletAfterCool.AvailableQty);
        Assert.Equal(20, palletAfterCool.LastCompletedOrder);
    }

    [Fact]
    public async Task FullDefectScrap_RescuedViaRework_ReturnsPalletToProductionAndProceedsToNextStage()
    {
        var token1 = await GetEmployeeQrTokenAsync(_client, "EMP-101");
        var token2 = await GetEmployeeQrTokenAsync(_client, "EMP-103");

        var scrapScan = await _client.PostAsJsonAsync(
            "/api/scans",
            new ScanHttpRequest(token1, "OP-PCB", "PLT-GPU-0001", DefectQty: 20m, GoodQty: 0m, DefectReasonCode: "BATCH_REFLOW"));
        Assert.Equal(HttpStatusCode.OK, scrapScan.StatusCode);

        var scrappedPallet = await GetPalletAsync(_client, "PLT-GPU-0001");
        Assert.Equal("scrapped", scrappedPallet.Status);
        Assert.Equal(0m, scrappedPallet.AvailableQty);

        var pendingRework = await SendPinGetAsync<List<ReworkQueueItem>>(_client, "/api/rework/queue?status=pending", "X-Supervisor-Pin", SupervisorPin);
        Assert.Single(pendingRework);
        Assert.Equal(20m, pendingRework[0].Qty);

        var rescueResponse = await SendPinPostAsync(
            _client,
            $"/api/rework/{pendingRework[0].Id}/resolve",
            new ResolveReworkRequest(true, "SUP-001"),
            "X-Supervisor-Pin",
            SupervisorPin);
        Assert.Equal(HttpStatusCode.OK, rescueResponse.StatusCode);

        var rescuedPallet = await GetPalletAsync(_client, "PLT-GPU-0001");
        Assert.Equal("in_production", rescuedPallet.Status);
        Assert.Equal(20m, rescuedPallet.AvailableQty);

        var coolScan = await _client.PostAsJsonAsync(
            "/api/scans",
            new ScanHttpRequest(token2, "OP-COOL", "PLT-GPU-0001"));
        Assert.Equal(HttpStatusCode.OK, coolScan.StatusCode);
        var coolOutcome = await coolScan.Content.ReadFromJsonAsync<ScanOutcome>();
        Assert.Equal(20m, coolOutcome!.UpdatedStats!.GoodQty);
    }

    [Fact]
    public async Task ReworkNotRepairable_MarksQueueItemScrapped_AndDoesNotCreatePhantomUnits()
    {
        var token = await GetEmployeeQrTokenAsync(_client, "EMP-101");

        var scanResponse = await _client.PostAsJsonAsync(
            "/api/scans",
            new ScanHttpRequest(token, "OP-PCB", "PLT-GPU-0001", DefectQty: 4m, GoodQty: 16m, DefectReasonCode: "CRACKED_PCB"));
        Assert.Equal(HttpStatusCode.OK, scanResponse.StatusCode);

        var palletBefore = await GetPalletAsync(_client, "PLT-GPU-0001");
        Assert.Equal(16m, palletBefore.AvailableQty);

        var pendingRework = await SendPinGetAsync<List<ReworkQueueItem>>(_client, "/api/rework/queue?status=pending", "X-Supervisor-Pin", SupervisorPin);
        Assert.Single(pendingRework);

        var scrapReworkResponse = await SendPinPostAsync(
            _client,
            $"/api/rework/{pendingRework[0].Id}/resolve",
            new ResolveReworkRequest(false, "SUP-001"),
            "X-Supervisor-Pin",
            SupervisorPin);
        Assert.Equal(HttpStatusCode.OK, scrapReworkResponse.StatusCode);
        var resolution = await scrapReworkResponse.Content.ReadFromJsonAsync<ReworkResolutionResult>();
        Assert.True(resolution!.Success);
        Assert.Equal("scrapped", resolution.Item!.Status);
        Assert.Null(resolution.ReturnScanEventId);

        var palletAfter = await GetPalletAsync(_client, "PLT-GPU-0001");
        Assert.Equal(16m, palletAfter.AvailableQty);

        var scrappedList = await SendPinGetAsync<List<ReworkQueueItem>>(_client, "/api/rework/queue?status=scrapped", "X-Supervisor-Pin", SupervisorPin);
        Assert.Single(scrappedList);
        Assert.Equal(pendingRework[0].Id, scrappedList[0].Id);
    }

    [Fact]
    public async Task OverlappingSystemicAndonDowntimes_WithPersonalAttendance_MergeIntervalsWithoutDoubleCounting()
    {
        var token = await GetEmployeeQrTokenAsync(_client, "EMP-101");

        var checkInResponse = await _client.PostAsJsonAsync("/api/attendance/check-in", new AttendanceBadgeRequest(token));
        Assert.Equal(HttpStatusCode.OK, checkInResponse.StatusCode);
        var attendance = await checkInResponse.Content.ReadFromJsonAsync<EmployeeShiftAttendance>();
        Assert.NotNull(attendance);

        var scanResponse = await _client.PostAsJsonAsync(
            "/api/scans",
            new ScanHttpRequest(token, "OP-PCB", "PLT-GPU-0001"));
        Assert.Equal(HttpStatusCode.OK, scanResponse.StatusCode);

        var downtime1Start = await SendPinPostAsync(
            _client,
            "/api/downtime/start",
            new StartDowntimeRequest(null, "POWER_OUTAGE", "Power failure", "SUP-001"),
            "X-Supervisor-Pin",
            SupervisorPin);
        Assert.Equal(HttpStatusCode.Created, downtime1Start.StatusCode);
        var downtime1 = await downtime1Start.Content.ReadFromJsonAsync<ShopDowntimeLog>();

        var downtime2Start = await SendPinPostAsync(
            _client,
            "/api/downtime/start",
            new StartDowntimeRequest(null, "NO_MATERIAL", "Material shortage", "SUP-001"),
            "X-Supervisor-Pin",
            SupervisorPin);
        Assert.Equal(HttpStatusCode.Created, downtime2Start.StatusCode);
        var downtime2 = await downtime2Start.Content.ReadFromJsonAsync<ShopDowntimeLog>();

        var downtime1Stop = await SendPinPostAsync(
            _client,
            $"/api/downtime/{downtime1!.Id}/stop",
            new StopDowntimeRequest("SUP-001"),
            "X-Supervisor-Pin",
            SupervisorPin);
        Assert.Equal(HttpStatusCode.OK, downtime1Stop.StatusCode);

        var downtime2Stop = await SendPinPostAsync(
            _client,
            $"/api/downtime/{downtime2!.Id}/stop",
            new StopDowntimeRequest("SUP-001"),
            "X-Supervisor-Pin",
            SupervisorPin);
        Assert.Equal(HttpStatusCode.OK, downtime2Stop.StatusCode);

        var checkOutResponse = await _client.PostAsJsonAsync("/api/attendance/check-out", new AttendanceBadgeRequest(token));
        Assert.Equal(HttpStatusCode.OK, checkOutResponse.StatusCode);

        var windowEnd = DateTimeOffset.UtcNow;
        var windowStart = windowEnd.AddHours(-2);
        await ExecuteSqlAsync(
            """
            UPDATE employee_shift_attendance
            SET checked_in_at = @WindowStart,
                checked_out_at = @WindowEnd
            WHERE id = @AttendanceId;
            """,
            new NpgsqlParameter("WindowStart", windowStart.UtcDateTime),
            new NpgsqlParameter("WindowEnd", windowEnd.UtcDateTime),
            new NpgsqlParameter("AttendanceId", attendance!.Id));

        await ExecuteSqlAsync(
            """
            UPDATE shop_downtime_logs
            SET started_at = @Start1,
                ended_at = @End1
            WHERE id = @Downtime1Id;
            """,
            new NpgsqlParameter("Start1", windowEnd.AddMinutes(-90).UtcDateTime),
            new NpgsqlParameter("End1", windowEnd.AddMinutes(-30).UtcDateTime),
            new NpgsqlParameter("Downtime1Id", downtime1.Id));

        await ExecuteSqlAsync(
            """
            UPDATE shop_downtime_logs
            SET started_at = @Start2,
                ended_at = @End2
            WHERE id = @Downtime2Id;
            """,
            new NpgsqlParameter("Start2", windowEnd.AddMinutes(-60).UtcDateTime),
            new NpgsqlParameter("End2", windowEnd.UtcDateTime),
            new NpgsqlParameter("Downtime2Id", downtime2.Id));

        var analytics = await SendPinGetAsync<ShiftAnalyticsResponse>(_client, "/api/analytics/shift", "X-Supervisor-Pin", SupervisorPin);
        var analyticsWorker = analytics.EmployeePerformance.Single(row => row.BadgeCode == "EMP-101");
        Assert.Equal(2.0000m, analyticsWorker.Summary.ShiftHours);
        Assert.Equal(1.5000m, analyticsWorker.Summary.ApprovedAuxiliaryHours);
        Assert.Equal(0.5000m, analyticsWorker.Summary.ProductionHours);
        Assert.Equal(analyticsWorker.Summary.ShiftHours, analyticsWorker.Summary.ApprovedAuxiliaryHours + analyticsWorker.Summary.ProductionHours);

        var payroll = await SendPinGetAsync<ShiftPayrollResponse>(_client, "/api/payroll/shift?baseHourlyRate=100", "X-Admin-Pin", AdminPin);
        var payrollWorker = payroll.Employees.Single(row => row.BadgeCode == "EMP-101");
        Assert.Equal(2.0000m, payrollWorker.Summary.ShiftHours);
        Assert.Equal(1.5000m, payrollWorker.Summary.ApprovedAuxiliaryHours);
        Assert.Equal(0.5000m, payrollWorker.Summary.ProductionHours);
        Assert.Equal(payrollWorker.Summary.ShiftHours, payrollWorker.Summary.ApprovedAuxiliaryHours + payrollWorker.Summary.ProductionHours);
        Assert.NotNull(payrollWorker.EstimatedPay);
    }

    [Fact]
    public async Task FeatureGating_DefectReasonEnforcement_AndRbac_FollowActiveFactoryPreset()
    {
        var rawCheckInLongBatch = await _client.PostAsJsonAsync("/api/attendance/check-in", new AttendanceBadgeRequest("EMP-101"));
        Assert.Equal(HttpStatusCode.Forbidden, rawCheckInLongBatch.StatusCode);
        Assert.Equal("INVALID_CREDENTIAL", await ReadErrorCodeAsync(rawCheckInLongBatch));

        await using (var conveyorFactory = CreateFactory("StandardConveyor"))
        using (var conveyorClient = conveyorFactory.CreateClient())
        {
            var conveyorProfile = await conveyorClient.GetFromJsonAsync<FactoryProfile>("/api/factory/profile");
            Assert.Equal("StandardConveyor", conveyorProfile!.PresetName);

            var unauthEmployees = await conveyorClient.GetAsync("/api/supervisor/employees");
            Assert.Equal(HttpStatusCode.Unauthorized, unauthEmployees.StatusCode);
            var unauthReworkQueue = await conveyorClient.GetAsync("/api/rework/queue");
            Assert.Equal(HttpStatusCode.Unauthorized, unauthReworkQueue.StatusCode);
            var unauthDowntime = await conveyorClient.GetAsync("/api/downtime/shift");
            Assert.Equal(HttpStatusCode.Unauthorized, unauthDowntime.StatusCode);
            var unauthNextShift = await conveyorClient.PostAsync("/api/shifts/next", null);
            Assert.Equal(HttpStatusCode.Unauthorized, unauthNextShift.StatusCode);

            var disabledReworkResolve = await SendPinPostAsync(
                conveyorClient,
                "/api/rework/1/resolve",
                new ResolveReworkRequest(true, "SUP-001"),
                "X-Supervisor-Pin",
                SupervisorPin);
            Assert.Equal(HttpStatusCode.Forbidden, disabledReworkResolve.StatusCode);
            Assert.Equal("FEATURE_DISABLED", await ReadErrorCodeAsync(disabledReworkResolve));

            var disabledCheckIn = await conveyorClient.PostAsJsonAsync(
                "/api/attendance/check-in",
                new AttendanceBadgeRequest("EMP-101"));
            Assert.Equal(HttpStatusCode.Forbidden, disabledCheckIn.StatusCode);
            Assert.Equal("FEATURE_DISABLED", await ReadErrorCodeAsync(disabledCheckIn));
        }

        await using (var qcFactory = CreateFactory("SerializedQc"))
        using (var qcClient = qcFactory.CreateClient())
        {
            var qcProfile = await qcClient.GetFromJsonAsync<FactoryProfile>("/api/factory/profile");
            Assert.Equal("SerializedQc", qcProfile!.PresetName);
            Assert.True(qcProfile.RequireDefectReason);
            Assert.True(qcProfile.EnableRework);

            var rawScanAttempt = await qcClient.PostAsJsonAsync(
                "/api/scans",
                new ScanHttpRequest("EMP-101", "OP-PCB", "PLT-GPU-0001"));
            Assert.Equal(HttpStatusCode.Forbidden, rawScanAttempt.StatusCode);
            var rawScanOutcome = await rawScanAttempt.Content.ReadFromJsonAsync<ScanOutcome>();
            Assert.Equal("INVALID_CREDENTIAL", rawScanOutcome!.ErrorCode);

            var rawAuxAttempt = await qcClient.PostAsJsonAsync(
                "/api/auxiliary/start",
                new StartAuxiliaryRequest("EMP-101", "AUX-CLEAN"));
            Assert.Equal(HttpStatusCode.Forbidden, rawAuxAttempt.StatusCode);
            Assert.Equal("INVALID_CREDENTIAL", await ReadErrorCodeAsync(rawAuxAttempt));

            var disabledCheckIn = await qcClient.PostAsJsonAsync(
                "/api/attendance/check-in",
                new AttendanceBadgeRequest("EMP-101"));
            Assert.Equal(HttpStatusCode.Forbidden, disabledCheckIn.StatusCode);
            Assert.Equal("FEATURE_DISABLED", await ReadErrorCodeAsync(disabledCheckIn));

            var token = await GetEmployeeQrTokenAsync(qcClient, "EMP-101");

            var missingReasonResponse = await qcClient.PostAsJsonAsync(
                "/api/scans",
                new ScanHttpRequest(token, "OP-PCB", "PLT-GPU-0001", DefectQty: 2m));
            Assert.Equal(HttpStatusCode.BadRequest, missingReasonResponse.StatusCode);
            var missingReasonOutcome = await missingReasonResponse.Content.ReadFromJsonAsync<ScanOutcome>();
            Assert.Equal("DEFECT_REASON_REQUIRED", missingReasonOutcome!.ErrorCode);

            var validDefectScan = await qcClient.PostAsJsonAsync(
                "/api/scans",
                new ScanHttpRequest(token, "OP-PCB", "PLT-GPU-0001", DefectQty: 2m, DefectReasonCode: "EQUIPMENT"));
            Assert.Equal(HttpStatusCode.OK, validDefectScan.StatusCode);

            var pendingRework = await SendPinGetAsync<List<ReworkQueueItem>>(qcClient, "/api/rework/queue?status=pending", "X-Supervisor-Pin", SupervisorPin);
            Assert.Single(pendingRework);
            Assert.Equal(2m, pendingRework[0].Qty);
            Assert.Equal("EQUIPMENT", pendingRework[0].DefectReasonCode);
        }
    }

    [Fact]
    public async Task MidShiftTransition_MovesActiveAuxiliaryToPendingApproval_AndIsolatesShiftBoards()
    {
        var shift1AuxWorker = await GetEmployeeQrTokenAsync(_client, "EMP-101");
        var shift1ScanWorker = await GetEmployeeQrTokenAsync(_client, "EMP-102");
        var shift2ScanWorker = await GetEmployeeQrTokenAsync(_client, "EMP-201");

        var startAuxResponse = await _client.PostAsJsonAsync(
            "/api/auxiliary/start",
            new StartAuxiliaryRequest(shift1AuxWorker, "AUX-CLEAN"));
        Assert.Equal(HttpStatusCode.OK, startAuxResponse.StatusCode);
        var startedAux = await startAuxResponse.Content.ReadFromJsonAsync<AuxiliaryWorkLog>();
        Assert.Equal("in_progress", startedAux!.Status);

        var shift1Scan = await _client.PostAsJsonAsync(
            "/api/scans",
            new ScanHttpRequest(shift1ScanWorker, "OP-PCB", "PLT-GPU-0001"));
        Assert.Equal(HttpStatusCode.OK, shift1Scan.StatusCode);

        var switchResponse = await SendPinPostAsync<object?>(
            _client,
            "/api/shifts/next",
            null,
            "X-Supervisor-Pin",
            SupervisorPin);
        Assert.Equal(HttpStatusCode.OK, switchResponse.StatusCode);
        var nextShift = await switchResponse.Content.ReadFromJsonAsync<Shift>();
        Assert.Equal(2, nextShift!.Id);
        Assert.True(nextShift.IsActive);

        var shift1AuxLogs = await _client.GetFromJsonAsync<List<AuxiliaryWorkLog>>("/api/auxiliary/logs?shiftId=1");
        Assert.Single(shift1AuxLogs!);
        Assert.Equal(startedAux.Id, shift1AuxLogs![0].Id);
        Assert.Equal("pending_approval", shift1AuxLogs[0].Status);
        Assert.NotNull(shift1AuxLogs[0].EndedAt);
        Assert.True(shift1AuxLogs[0].DurationMinutes > 0m);

        var boardAfterSwitch = await _client.GetFromJsonAsync<ShiftBoardResponse>("/api/board");
        Assert.Equal(2, boardAfterSwitch!.ActiveShift.Id);
        Assert.Empty(boardAfterSwitch.Rows);

        var shift2Scan = await _client.PostAsJsonAsync(
            "/api/scans",
            new ScanHttpRequest(shift2ScanWorker, "OP-PCB", "PLT-GPU-0002"));
        Assert.Equal(HttpStatusCode.OK, shift2Scan.StatusCode);

        var boardShift2 = await _client.GetFromJsonAsync<ShiftBoardResponse>("/api/board");
        Assert.Equal(2, boardShift2!.ActiveShift.Id);
        Assert.Single(boardShift2.Rows);
        Assert.Equal("EMP-201", boardShift2.Rows[0].BadgeCode);
        Assert.Equal(20m, boardShift2.Rows[0].GoodQty);

        var recentShift2 = await SendPinGetAsync<List<RecentScanEventDto>>(_client, "/api/scans/recent?limit=10", "X-Supervisor-Pin", SupervisorPin);
        Assert.Single(recentShift2);
        Assert.Equal("PLT-GPU-0002", recentShift2[0].PalletQrCode);

        var shift1ScanCount = await ExecuteScalarAsync<long>("SELECT COUNT(*) FROM scan_events WHERE shift_id = 1 AND event_type = 'scan';");
        var shift2ScanCount = await ExecuteScalarAsync<long>("SELECT COUNT(*) FROM scan_events WHERE shift_id = 2 AND event_type = 'scan';");
        Assert.Equal(1L, shift1ScanCount);
        Assert.Equal(1L, shift2ScanCount);
    }

    private WebApplicationFactory<Program> CreateFactory(string presetName)
    {
        return new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseSetting("KPI_DB_CONNECTION", _fixture.ConnectionString);
                builder.UseSetting("ConnectionStrings:Postgres", _fixture.ConnectionString);
                builder.UseSetting("FactoryProfile:Preset", presetName);
                builder.UseSetting("PaceLimiter:MinimumIntervalSeconds", "0");
                builder.UseSetting("PaceLimiter:MaxScansPerWindow", "200");
                builder.UseSetting("PaceLimiter:WindowSeconds", "60");
                builder.UseSetting("SupervisorAuth:Pin", SupervisorPin);
                builder.UseSetting("AdminAuth:Pin", AdminPin);
                builder.UseSetting("SupervisorAuth:Required", "true");
                builder.UseSetting("KioskAuth:RequireQrToken", "true");
            });
    }

    private async Task<Pallet> GetPalletAsync(HttpClient client, string qrCode)
    {
        var pallets = await client.GetFromJsonAsync<List<Pallet>>("/api/pallets");
        return pallets!.Single(item => item.QrCode == qrCode);
    }

    private async Task<string> GetEmployeeQrTokenAsync(HttpClient client, string badgeCode)
    {
        var employees = await SendPinGetAsync<List<Employee>>(client, "/api/supervisor/employees", "X-Supervisor-Pin", SupervisorPin);
        return employees.Single(item => item.BadgeCode == badgeCode).QrToken;
    }

    private static async Task<T> SendPinGetAsync<T>(HttpClient client, string url, string headerName, string pin)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add(headerName, pin);
        var response = await client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        var value = await response.Content.ReadFromJsonAsync<T>();
        return value!;
    }

    private static async Task<HttpResponseMessage> SendPinPostAsync<T>(HttpClient client, string url, T? payload, string headerName, string pin)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Headers.Add(headerName, pin);
        if (payload is not null)
        {
            request.Content = JsonContent.Create(payload);
        }

        return await client.SendAsync(request);
    }

    private static async Task<string?> ReadErrorCodeAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(body);
        return doc.RootElement.TryGetProperty("errorCode", out var codeElement)
            ? codeElement.GetString()
            : null;
    }

    private async Task<T> ExecuteScalarAsync<T>(string sql, params NpgsqlParameter[] parameters)
    {
        await using var connection = new NpgsqlConnection(_fixture.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddRange(parameters);
        var result = await command.ExecuteScalarAsync();
        return (T)Convert.ChangeType(result!, typeof(T));
    }

    private async Task ExecuteSqlAsync(string sql, params NpgsqlParameter[] parameters)
    {
        await using var connection = new NpgsqlConnection(_fixture.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddRange(parameters);
        await command.ExecuteNonQueryAsync();
    }
}
