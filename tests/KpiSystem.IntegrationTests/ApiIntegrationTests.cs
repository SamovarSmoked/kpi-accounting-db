using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using KpiSystem.Api;
using KpiSystem.Domain;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace KpiSystem.IntegrationTests;

[Collection("Postgres")]
public sealed class ApiIntegrationTests : IAsyncLifetime
{
    private const string SupervisorPin = "1234";
    private const string AdminPin = "9999";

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
                builder.UseSetting("SupervisorAuth:Pin", SupervisorPin);
                builder.UseSetting("AdminAuth:Pin", AdminPin);
                builder.UseSetting("SupervisorAuth:Required", "true");
                builder.UseSetting("AuthRateLimit:MaxFailedAttempts", "5");
                builder.UseSetting("AuthRateLimit:WindowSeconds", "60");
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
    public async Task PublicEmployeesEndpoint_HidesQrToken_WhileSupervisorEndpointRequiresPin()
    {
        var publicJson = await _client.GetStringAsync("/api/employees");
        using var publicDoc = JsonDocument.Parse(publicJson);
        Assert.True(publicDoc.RootElement.GetArrayLength() > 0);
        Assert.False(publicDoc.RootElement[0].TryGetProperty("qrToken", out _));

        var unauthorized = await _client.GetAsync("/api/supervisor/employees");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/supervisor/employees");
        request.Headers.Add("X-Supervisor-Pin", SupervisorPin);
        var authorized = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, authorized.StatusCode);

        var employees = await authorized.Content.ReadFromJsonAsync<List<Employee>>();
        Assert.NotNull(employees);
        Assert.All(employees!, employee => Assert.StartsWith("KPIW:", employee.QrToken));
    }

    [Fact]
    public async Task PostScan_RejectsRawBadgeWhenQrTokenRequired_AndAcceptsValidToken()
    {
        var rawBadgeResponse = await _client.PostAsJsonAsync(
            "/api/scans",
            new ScanHttpRequest("EMP-101", "OP-PCB", "PLT-GPU-0001"));
        Assert.Equal(HttpStatusCode.Forbidden, rawBadgeResponse.StatusCode);

        var token1 = await GetEmployeeQrTokenAsync("EMP-101");
        var token2 = await GetEmployeeQrTokenAsync("EMP-102");

        var firstResponse = await _client.PostAsJsonAsync(
            "/api/scans",
            new ScanHttpRequest(token1, "OP-PCB", "PLT-GPU-0001", DefectQty: 2m));

        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);
        var firstOutcome = await firstResponse.Content.ReadFromJsonAsync<ScanOutcome>();
        Assert.NotNull(firstOutcome);
        Assert.True(firstOutcome!.Success);
        Assert.Equal(18m, firstOutcome.UpdatedStats!.GoodQty);

        var duplicateResponse = await _client.PostAsJsonAsync(
            "/api/scans",
            new ScanHttpRequest(token2, "OP-PCB", "PLT-GPU-0001"));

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
        var token = await GetEmployeeQrTokenAsync("EMP-101");

        var firstResponse = await _client.PostAsJsonAsync(
            "/api/scans",
            new ScanHttpRequest(token, "OP-PCB", "PLT-GPU-0001"));

        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);

        var secondResponse = await _client.PostAsJsonAsync(
            "/api/scans",
            new ScanHttpRequest(token, "OP-PCB", "PLT-GPU-0002"));

        Assert.Equal(HttpStatusCode.TooManyRequests, secondResponse.StatusCode);
        var rejectedOutcome = await secondResponse.Content.ReadFromJsonAsync<ScanOutcome>();
        Assert.False(rejectedOutcome!.Success);
        Assert.Equal("PACE_TOO_FAST", rejectedOutcome.ErrorCode);
    }

    [Fact]
    public async Task PostScan_AlternatingBadgeAndToken_CannotBypassPaceLimiter()
    {
        await using var relaxedFactory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseSetting("KPI_DB_CONNECTION", _fixture.ConnectionString);
                builder.UseSetting("ConnectionStrings:Postgres", _fixture.ConnectionString);
                builder.UseSetting("PaceLimiter:MinimumIntervalSeconds", "5");
                builder.UseSetting("SupervisorAuth:Pin", SupervisorPin);
                builder.UseSetting("KioskAuth:RequireQrToken", "false");
            });

        using var relaxedClient = relaxedFactory.CreateClient();
        var token = await GetEmployeeQrTokenAsync("EMP-101");

        var firstResponse = await relaxedClient.PostAsJsonAsync(
            "/api/scans",
            new ScanHttpRequest("EMP-101", "OP-PCB", "PLT-GPU-0001"));
        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);

        var bypassAttempt = await relaxedClient.PostAsJsonAsync(
            "/api/scans",
            new ScanHttpRequest(token, "OP-PCB", "PLT-GPU-0002"));
        Assert.Equal(HttpStatusCode.TooManyRequests, bypassAttempt.StatusCode);
    }

    [Fact]
    public async Task SupervisorEndpoints_RequireValidPin()
    {
        var token = await GetEmployeeQrTokenAsync("EMP-101");
        var scanResponse = await _client.PostAsJsonAsync(
            "/api/scans",
            new ScanHttpRequest(token, "OP-PCB", "PLT-GPU-0001"));
        Assert.Equal(HttpStatusCode.OK, scanResponse.StatusCode);

        var unauthorizedSwitch = await _client.PostAsync("/api/shifts/next", null);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorizedSwitch.StatusCode);

        var unauthorizedApprove = await _client.PostAsJsonAsync(
            "/api/auxiliary/1/approve",
            new ApproveAuxiliaryRequest("Self", true));
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorizedApprove.StatusCode);

        using var switchRequest = new HttpRequestMessage(HttpMethod.Post, "/api/shifts/next");
        switchRequest.Headers.Add("X-Supervisor-Pin", SupervisorPin);
        var switchResponse = await _client.SendAsync(switchRequest);
        Assert.Equal(HttpStatusCode.OK, switchResponse.StatusCode);

        var nextShift = await switchResponse.Content.ReadFromJsonAsync<Shift>();
        Assert.NotNull(nextShift);
        Assert.Equal(2, nextShift!.Id);
        Assert.True(nextShift.IsActive);

        var board = await _client.GetFromJsonAsync<ShiftBoardResponse>("/api/board");
        Assert.Equal(2, board!.ActiveShift.Id);
        Assert.Empty(board.Rows);
    }

    [Fact]
    public async Task ProductAndWorkstationTypeEndpoints_RequireAdminPin_RejectSupervisorWith403_AndCreateCustomRoute()
    {
        var unauthWs = await _client.PostAsJsonAsync(
            "/api/workstation-types",
            new CreateWorkstationTypeRequest("WS-LASER", "Лазер"));
        Assert.Equal(HttpStatusCode.Unauthorized, unauthWs.StatusCode);

        var unauthProduct = await _client.PostAsJsonAsync(
            "/api/products",
            new CreateProductRequest("GPU-NEW", "New GPU", 100m, 200m));
        Assert.Equal(HttpStatusCode.Unauthorized, unauthProduct.StatusCode);

        await AssertSupervisorForbiddenAsync(HttpMethod.Post, "/api/workstation-types", new CreateWorkstationTypeRequest("WS-LASER", "Лазер"));
        await AssertSupervisorForbiddenAsync(HttpMethod.Post, "/api/operations", new CreateOperationRequest("OP-X", "X", 20m, 1m));
        await AssertSupervisorForbiddenAsync(HttpMethod.Post, "/api/products", new CreateProductRequest("GPU-NEW", "New GPU", 100m, 200m));
        await AssertSupervisorForbiddenAsync(HttpMethod.Post, "/api/employees", new CreateEmployeeRequest("EMP-999", "Test User"));
        await AssertSupervisorForbiddenAsync(HttpMethod.Patch, "/api/employees/1/role", new UpdateEmployeeRoleRequest(SystemRoles.Admin));
        await AssertSupervisorForbiddenAsync(HttpMethod.Get, "/api/payroll/shift");

        using var wsRequest = new HttpRequestMessage(HttpMethod.Post, "/api/workstation-types")
        {
            Content = JsonContent.Create(new CreateWorkstationTypeRequest("WS-LASER", "Лазерне гравіювання"))
        };
        wsRequest.Headers.Add("X-Admin-Pin", AdminPin);
        var wsResponse = await _client.SendAsync(wsRequest);
        Assert.Equal(HttpStatusCode.Created, wsResponse.StatusCode);
        var createdWs = await wsResponse.Content.ReadFromJsonAsync<WorkstationType>();
        Assert.NotNull(createdWs);

        using var opRequest = new HttpRequestMessage(HttpMethod.Post, "/api/operations")
        {
            Content = JsonContent.Create(new CreateOperationRequest("OP-LASER", "Гравіювання", 30m, 1.0m, WorkstationTypeId: createdWs!.Id))
        };
        opRequest.Headers.Add("X-Admin-Pin", AdminPin);
        var opResponse = await _client.SendAsync(opRequest);
        Assert.Equal(HttpStatusCode.Created, opResponse.StatusCode);
        var createdOp = await opResponse.Content.ReadFromJsonAsync<Operation>();
        Assert.Equal(createdWs.Id, createdOp!.WorkstationTypeId);

        var operations = await _client.GetFromJsonAsync<List<Operation>>("/api/operations");
        var packOp = operations!.Single(op => op.Code == "OP-PACK");
        var soldOp = operations!.Single(op => op.Code == "OP-SOLD");

        using var productRequest = new HttpRequestMessage(HttpMethod.Post, "/api/products")
        {
            Content = JsonContent.Create(new CreateProductRequest(
                "GPU-ROUTE-1",
                "Route Test GPU",
                150m,
                290m,
                [
                    new RouteStepInput(createdOp.Id, 10),
                    new RouteStepInput(packOp.Id, 20),
                    new RouteStepInput(soldOp.Id, 30)
                ]))
        };
        productRequest.Headers.Add("X-Admin-Pin", AdminPin);
        var productResponse = await _client.SendAsync(productRequest);
        Assert.Equal(HttpStatusCode.Created, productResponse.StatusCode);

        var createdProduct = await productResponse.Content.ReadFromJsonAsync<ProductWithRouteResponse>();
        Assert.NotNull(createdProduct);
        Assert.Equal(3, createdProduct!.RouteSteps.Count);

        var fetchedRoutes = await _client.GetFromJsonAsync<List<ProductRouteStep>>($"/api/products/routes?productId={createdProduct.Product.Id}");
        Assert.NotNull(fetchedRoutes);
        Assert.Equal("OP-LASER", fetchedRoutes![0].OperationCode);
        Assert.Equal("WS-LASER", fetchedRoutes[0].WorkstationTypeCode);
    }

    [Fact]
    public async Task RoleAuth_VerifyRoleUpdateAnalytics_AndBruteForceLockout()
    {
        var supVerifyResponse = await _client.PostAsJsonAsync(
            "/api/auth/verify",
            new VerifyRolePinRequest(SupervisorPin, SystemRoles.Supervisor));
        Assert.Equal(HttpStatusCode.OK, supVerifyResponse.StatusCode);
        using (var supDoc = JsonDocument.Parse(await supVerifyResponse.Content.ReadAsStringAsync()))
        {
            Assert.Equal(SystemRoles.Supervisor, supDoc.RootElement.GetProperty("role").GetString());
        }

        var escalationAttempt = await _client.PostAsJsonAsync(
            "/api/auth/verify",
            new VerifyRolePinRequest(SupervisorPin, SystemRoles.Admin));
        Assert.Equal(HttpStatusCode.Forbidden, escalationAttempt.StatusCode);

        var adminVerifyResponse = await _client.PostAsJsonAsync(
            "/api/auth/verify",
            new VerifyRolePinRequest(AdminPin, SystemRoles.Admin));
        Assert.Equal(HttpStatusCode.OK, adminVerifyResponse.StatusCode);
        using (var adminDoc = JsonDocument.Parse(await adminVerifyResponse.Content.ReadAsStringAsync()))
        {
            Assert.Equal(SystemRoles.Admin, adminDoc.RootElement.GetProperty("role").GetString());
        }

        using var updateRoleRequest = new HttpRequestMessage(HttpMethod.Patch, "/api/employees/1/role")
        {
            Content = JsonContent.Create(new UpdateEmployeeRoleRequest(SystemRoles.Director, true, "Директор"))
        };
        updateRoleRequest.Headers.Add("X-Admin-Pin", AdminPin);
        var updateRoleResponse = await _client.SendAsync(updateRoleRequest);
        Assert.Equal(HttpStatusCode.OK, updateRoleResponse.StatusCode);
        var updatedEmployee = await updateRoleResponse.Content.ReadFromJsonAsync<Employee>();
        Assert.Equal(SystemRoles.Director, updatedEmployee!.SystemRole);

        var token = await GetEmployeeQrTokenAsync("EMP-102");
        var scanResponse = await _client.PostAsJsonAsync(
            "/api/scans",
            new ScanHttpRequest(token, "OP-PCB", "PLT-GPU-0001", DefectQty: 1m));
        Assert.Equal(HttpStatusCode.OK, scanResponse.StatusCode);

        using var analyticsRequest = new HttpRequestMessage(HttpMethod.Get, "/api/analytics/shift");
        analyticsRequest.Headers.Add("X-Supervisor-Pin", SupervisorPin);
        var analyticsResponse = await _client.SendAsync(analyticsRequest);
        Assert.Equal(HttpStatusCode.OK, analyticsResponse.StatusCode);
        var analytics = await analyticsResponse.Content.ReadFromJsonAsync<ShiftAnalyticsResponse>();
        Assert.NotNull(analytics);
        Assert.Equal(19m, analytics!.TotalGoodQty);
        Assert.Equal(1m, analytics.TotalDefectQty);
        Assert.Single(analytics.HourlyBuckets);
        Assert.Equal(30, analytics.PalletStatuses.InProduction);
        Assert.True(analytics.OverallEfficiency > 0m);
        Assert.Equal(5, analytics.OperationBreakdown.Count);

        for (var attempt = 0; attempt < 5; attempt++)
        {
            var wrongAttempt = await _client.PostAsJsonAsync(
                "/api/auth/verify",
                new VerifyRolePinRequest("0000", SystemRoles.Supervisor));
            Assert.Equal(HttpStatusCode.Unauthorized, wrongAttempt.StatusCode);
        }

        var lockedAttempt = await _client.PostAsJsonAsync(
            "/api/auth/verify",
            new VerifyRolePinRequest(SupervisorPin, SystemRoles.Supervisor));
        Assert.Equal(HttpStatusCode.TooManyRequests, lockedAttempt.StatusCode);
    }

    private async Task AssertSupervisorForbiddenAsync(HttpMethod method, string url, object? payload = null)
    {
        using var request = new HttpRequestMessage(method, url);
        request.Headers.Add("X-Supervisor-Pin", SupervisorPin);
        if (payload is not null)
        {
            request.Content = JsonContent.Create(payload);
        }

        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private async Task<string> GetEmployeeQrTokenAsync(string badgeCode)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/supervisor/employees");
        request.Headers.Add("X-Supervisor-Pin", SupervisorPin);
        var response = await _client.SendAsync(request);
        response.EnsureSuccessStatusCode();

        var employees = await response.Content.ReadFromJsonAsync<List<Employee>>();
        return employees!.Single(item => item.BadgeCode == badgeCode).QrToken;
    }
}
