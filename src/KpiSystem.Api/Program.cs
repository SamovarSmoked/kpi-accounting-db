using KpiSystem.Api;
using KpiSystem.Domain;
using KpiSystem.Ingestion;
using KpiSystem.Storage;
using Microsoft.AspNetCore.SignalR;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

var configuredConnection = builder.Configuration["KPI_DB_CONNECTION"];
var connectionString = !string.IsNullOrWhiteSpace(configuredConnection)
    ? configuredConnection
    : builder.Configuration.GetConnectionString("Postgres")
      ?? "Host=localhost;Port=5432;Database=kpi_system;Username=kpi_user;Password=kpi_password";

var paceSection = builder.Configuration.GetSection("PaceLimiter");
var minIntervalSeconds = paceSection.GetValue("MinimumIntervalSeconds", 2d);
var maxScansPerWindow = paceSection.GetValue("MaxScansPerWindow", 20);
var windowSeconds = paceSection.GetValue("WindowSeconds", 60d);

builder.Services.AddSingleton<IKpiRepository>(_ => new PostgresKpiRepository(connectionString));
builder.Services.AddSingleton<IShiftBoardCache>(_ => new ShiftBoardCache());
builder.Services.AddSingleton<KpiEngineService>();
builder.Services.AddSingleton<IPaceLimiter>(_ => new SlidingWindowPaceLimiter(new PaceLimiterOptions(
    TimeSpan.FromSeconds(minIntervalSeconds),
    maxScansPerWindow,
    TimeSpan.FromSeconds(windowSeconds))));
builder.Services.AddSingleton<ScanIngestionService>();
builder.Services.AddHostedService<ShiftCacheWarmUpHostedService>();
builder.Services.AddSignalR();

var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();

app.MapHub<KpiBoardHub>("/hubs/kpi-board");

app.MapGet("/api/health", (IShiftBoardCache cache) =>
    Results.Ok(new { status = "ok", activeShiftId = cache.ActiveShiftId }));

app.MapGet("/api/board", async (
    IKpiRepository repository,
    IShiftBoardCache cache,
    CancellationToken cancellationToken) =>
{
    var activeShift = await repository.GetActiveShiftAsync(cancellationToken);
    var employees = await repository.GetEmployeesAsync(cancellationToken);
    var operations = await repository.GetOperationsAsync(cancellationToken);
    var salesSummary = await repository.GetSalesSummaryAsync(activeShift.Id, cancellationToken);

    var employeeById = employees.ToDictionary(employee => employee.Id);
    var operationById = operations.ToDictionary(operation => operation.Id);
    var snapshot = cache.GetBoardSnapshot();
    var hoursWorked = Math.Max(1m, (decimal)(DateTimeOffset.UtcNow - activeShift.StartedAt).TotalHours);

    var rows = new List<BoardRowDto>();
    foreach (var employeeEntry in snapshot)
    {
        if (!employeeById.TryGetValue(employeeEntry.Key, out var employee))
        {
            continue;
        }

        foreach (var operationEntry in employeeEntry.Value)
        {
            if (!operationById.TryGetValue(operationEntry.Key, out var operation))
            {
                continue;
            }

            var stats = operationEntry.Value;
            var kpi = KpiCalculator.Calculate(stats, operation, hoursWorked);
            rows.Add(new BoardRowDto(
                employee.Id,
                employee.BadgeCode,
                employee.FullName,
                operation.Id,
                operation.Code,
                operation.Name,
                stats.GoodQty,
                stats.DefectQty,
                stats.PalletsCount,
                kpi.Score,
                kpi.ExecutionRate,
                kpi.QualityFactor,
                stats.LastScanAt));
        }
    }

    var orderedRows = rows
        .OrderBy(row => row.BadgeCode, StringComparer.OrdinalIgnoreCase)
        .ThenBy(row => row.OperationCode, StringComparer.OrdinalIgnoreCase)
        .ToList();

    return Results.Ok(new ShiftBoardResponse(activeShift, orderedRows, salesSummary));
});

app.MapPost("/api/scans", async (
    ScanHttpRequest request,
    ScanIngestionService ingestionService,
    IShiftBoardCache cache,
    IHubContext<KpiBoardHub> hubContext,
    CancellationToken cancellationToken) =>
{
    if (string.IsNullOrWhiteSpace(request.BadgeCode) ||
        string.IsNullOrWhiteSpace(request.OperationCode) ||
        string.IsNullOrWhiteSpace(request.PalletQrCode))
    {
        return Results.BadRequest(new ScanOutcome(
            false,
            "INVALID_REQUEST",
            "BadgeCode, OperationCode та PalletQrCode є обов'язковими.",
            null,
            null,
            null));
    }

    var command = new PalletScanCommand(
        request.BadgeCode,
        request.OperationCode,
        request.PalletQrCode,
        request.DefectQty,
        request.OverrideGoodQty);

    var outcome = await ingestionService.IngestPalletScanAsync(command, cancellationToken);
    if (!outcome.Success)
    {
        return outcome.ErrorCode switch
        {
            "PACE_TOO_FAST" or "PACE_WINDOW_EXCEEDED" =>
                Results.Json(outcome, statusCode: StatusCodes.Status429TooManyRequests),
            "DUPLICATE_SCAN" => Results.Conflict(outcome),
            "NOT_FOUND" => Results.NotFound(outcome),
            _ => Results.BadRequest(outcome)
        };
    }

    var notification = new BoardUpdateNotification(
        cache.ActiveShiftId,
        request.BadgeCode.Trim(),
        request.OperationCode.Trim(),
        request.PalletQrCode.Trim(),
        outcome);

    await hubContext.Clients.All.SendAsync("ScanRecorded", notification, cancellationToken);
    return Results.Ok(outcome);
});

app.MapGet("/api/employees", async (IKpiRepository repository, CancellationToken cancellationToken) =>
    Results.Ok(await repository.GetEmployeesAsync(cancellationToken)));

app.MapPost("/api/employees", async (
    CreateEmployeeRequest request,
    IKpiRepository repository,
    CancellationToken cancellationToken) =>
{
    if (string.IsNullOrWhiteSpace(request.BadgeCode) || string.IsNullOrWhiteSpace(request.FullName))
    {
        return Results.BadRequest(new { error = "BadgeCode та FullName є обов'язковими." });
    }

    try
    {
        var employee = await repository.AddEmployeeAsync(
            request.BadgeCode,
            request.FullName,
            request.DefaultShiftId,
            string.IsNullOrWhiteSpace(request.RoleTitle) ? "Оператор" : request.RoleTitle,
            cancellationToken);

        return Results.Created($"/api/employees/{employee.Id}", employee);
    }
    catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
    {
        return Results.Conflict(new { error = $"Працівник із бейджем {request.BadgeCode} вже існує." });
    }
});

app.MapGet("/api/operations", async (IKpiRepository repository, CancellationToken cancellationToken) =>
    Results.Ok(await repository.GetOperationsAsync(cancellationToken)));

app.MapPost("/api/operations", async (
    CreateOperationRequest request,
    IKpiRepository repository,
    CancellationToken cancellationToken) =>
{
    if (string.IsNullOrWhiteSpace(request.Code) ||
        string.IsNullOrWhiteSpace(request.Name) ||
        request.NormPerHour <= 0m)
    {
        return Results.BadRequest(new { error = "Code, Name та NormPerHour > 0 є обов'язковими." });
    }

    try
    {
        var operation = await repository.AddOperationAsync(
            request.Code,
            request.Name,
            request.NormPerHour,
            request.KpiWeight,
            request.IsPacking,
            request.IsFinalSale,
            cancellationToken);

        return Results.Created($"/api/operations/{operation.Id}", operation);
    }
    catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
    {
        return Results.Conflict(new { error = $"Операція {request.Code} вже існує." });
    }
});

app.MapGet("/api/pallets", async (IKpiRepository repository, CancellationToken cancellationToken) =>
    Results.Ok(await repository.GetPalletsAsync(cancellationToken)));

app.MapPost("/api/pallets", async (
    CreatePalletRequest request,
    IKpiRepository repository,
    CancellationToken cancellationToken) =>
{
    if (string.IsNullOrWhiteSpace(request.QrCode) || request.ProductId <= 0 || request.PlannedQty <= 0m)
    {
        return Results.BadRequest(new { error = "QrCode, ProductId > 0 та PlannedQty > 0 є обов'язковими." });
    }

    try
    {
        var pallet = await repository.AddPalletAsync(
            request.QrCode,
            request.ProductId,
            request.PlannedQty,
            cancellationToken);

        return Results.Created($"/api/pallets/{pallet.Id}", pallet);
    }
    catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
    {
        return Results.Conflict(new { error = $"Палета {request.QrCode} вже існує." });
    }
    catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.ForeignKeyViolation)
    {
        return Results.BadRequest(new { error = $"Товар {request.ProductId} не знайдено." });
    }
});

app.MapGet("/api/products", async (IKpiRepository repository, CancellationToken cancellationToken) =>
    Results.Ok(await repository.GetProductsAsync(cancellationToken)));

app.MapPatch("/api/products/{sku}/price", async (
    string sku,
    UpdateProductPriceRequest request,
    IKpiRepository repository,
    CancellationToken cancellationToken) =>
{
    if (request.SalePrice < 0m)
    {
        return Results.BadRequest(new { error = "SalePrice не може бути від'ємним." });
    }

    var updated = await repository.UpdateProductPriceAsync(sku, request.SalePrice, cancellationToken);
    return updated is null
        ? Results.NotFound(new { error = $"Товар {sku} не знайдено." })
        : Results.Ok(updated);
});

app.MapPost("/api/shifts/next", async (
    KpiEngineService engineService,
    IHubContext<KpiBoardHub> hubContext,
    CancellationToken cancellationToken) =>
{
    var nextShift = await engineService.SwitchToNextShiftAsync(cancellationToken);
    await hubContext.Clients.All.SendAsync("ShiftSwitched", nextShift, cancellationToken);
    return Results.Ok(nextShift);
});

app.MapGet("/api/sales/summary", async (
    int? shiftId,
    IKpiRepository repository,
    CancellationToken cancellationToken) =>
    Results.Ok(await repository.GetSalesSummaryAsync(shiftId, cancellationToken)));

app.Run();

public partial class Program
{
}
