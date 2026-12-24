using KpiSystem.Api;
using KpiSystem.Domain;
using KpiSystem.Domain.Policies;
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

var timeBoxSection = builder.Configuration.GetSection("AuxiliaryTimeBox");
var timeBoxMode = timeBoxSection.GetValue("Mode", "shift_ratio");
var shiftRatio = timeBoxSection.GetValue("ShiftRatio", 0.15m);
var fixedMinutes = timeBoxSection.GetValue("FixedMinutes", 60m);
var standardShiftHours = timeBoxSection.GetValue("StandardShiftHours", 8m);

var defaultPrinterMac = builder.Configuration["TsplPrinter:DefaultBluetoothMac"] ?? string.Empty;
var configuredSupervisorPin = builder.Configuration["KPI_SUPERVISOR_PIN"];
var supervisorPin = !string.IsNullOrWhiteSpace(configuredSupervisorPin)
    ? configuredSupervisorPin
    : builder.Configuration["SupervisorAuth:Pin"] ?? "1234";
var configuredAdminPin = builder.Configuration["KPI_ADMIN_PIN"];
var adminPin = !string.IsNullOrWhiteSpace(configuredAdminPin)
    ? configuredAdminPin
    : builder.Configuration["AdminAuth:Pin"] ?? "9999";
var supervisorAuthRequired = builder.Configuration.GetValue("SupervisorAuth:Required", true);
var maxFailedPinAttempts = builder.Configuration.GetValue("AuthRateLimit:MaxFailedAttempts", 5);
var authRateLimitWindowSeconds = builder.Configuration.GetValue("AuthRateLimit:WindowSeconds", 60d);
var requireQrToken = builder.Configuration.GetValue("KioskAuth:RequireQrToken", true);

var profileSection = builder.Configuration.GetSection("FactoryProfile");
var configuredPreset = builder.Configuration["KPI_FACTORY_PRESET"];
var presetName = !string.IsNullOrWhiteSpace(configuredPreset)
    ? configuredPreset
    : profileSection["Preset"] ?? "StandardConveyor";
var baseProfile = FactoryPresets.ResolvePreset(presetName);
var factoryProfile = baseProfile with
{
    PayPolicy = profileSection["PayPolicy"] is { Length: > 0 } payOverride ? payOverride.Trim() : baseProfile.PayPolicy,
    ShiftTimePolicy = profileSection["ShiftTimePolicy"] is { Length: > 0 } shiftTimeOverride ? shiftTimeOverride.Trim() : baseProfile.ShiftTimePolicy,
    DefectPolicy = profileSection["DefectPolicy"] is { Length: > 0 } defectOverride ? defectOverride.Trim() : baseProfile.DefectPolicy,
    PalletFlowPolicy = profileSection["PalletFlowPolicy"] is { Length: > 0 } flowOverride ? flowOverride.Trim() : baseProfile.PalletFlowPolicy,
    ScanRulePolicy = profileSection["ScanRulePolicy"] is { Length: > 0 } ruleOverride ? ruleOverride.Trim() : baseProfile.ScanRulePolicy,
    EnableRework = profileSection.GetValue<bool?>("EnableRework") ?? baseProfile.EnableRework,
    AllowPartialPalletScans = profileSection.GetValue<bool?>("AllowPartialPalletScans") ?? baseProfile.AllowPartialPalletScans,
    RequireDefectReason = profileSection.GetValue<bool?>("RequireDefectReason") ?? baseProfile.RequireDefectReason,
    EnablePersonalCheckIn = profileSection.GetValue<bool?>("EnablePersonalCheckIn") ?? baseProfile.EnablePersonalCheckIn,
    EnableShopDowntime = profileSection.GetValue<bool?>("EnableShopDowntime") ?? baseProfile.EnableShopDowntime,
    EnableScanReversal = profileSection.GetValue<bool?>("EnableScanReversal") ?? baseProfile.EnableScanReversal
};

var multiplierPolicyInstance = new KpiMultiplierPolicy(StandardShiftHours: standardShiftHours);
var policyRegistry = new FactoryPolicyRegistry(multiplierPolicyInstance);
var payPolicyInstance = policyRegistry.ResolvePayPolicy(factoryProfile.PayPolicy);
var shiftTimePolicyInstance = policyRegistry.ResolveShiftTimePolicy(factoryProfile.ShiftTimePolicy);
var defectPolicyInstance = policyRegistry.ResolveDefectPolicy(factoryProfile.DefectPolicy);
var palletFlowPolicyInstance = policyRegistry.ResolvePalletFlowPolicy(factoryProfile.PalletFlowPolicy);
var scanRulePolicyInstance = policyRegistry.ResolveScanRulePolicy(factoryProfile.ScanRulePolicy);
var hasWebhookEndpoints = (builder.Configuration.GetSection("Webhooks:Endpoints").Get<string[]>() ?? [])
    .Any(endpoint => !string.IsNullOrWhiteSpace(endpoint));

builder.Services.AddHttpClient();
builder.Services.AddSingleton(_ => new RoleAuthHelper(supervisorPin, adminPin, supervisorAuthRequired));
builder.Services.AddSingleton(_ => new PinAuthRateLimiter(maxFailedPinAttempts, TimeSpan.FromSeconds(authRateLimitWindowSeconds)));

builder.Services.AddSingleton(factoryProfile);
builder.Services.AddSingleton(multiplierPolicyInstance);
builder.Services.AddSingleton(policyRegistry);
builder.Services.AddSingleton(payPolicyInstance);
builder.Services.AddSingleton(shiftTimePolicyInstance);
builder.Services.AddSingleton(defectPolicyInstance);
builder.Services.AddSingleton(palletFlowPolicyInstance);
builder.Services.AddSingleton(scanRulePolicyInstance);

if (hasWebhookEndpoints)
{
    builder.Services.AddSingleton<IDomainEventDispatcher, WebhookEventDispatcher>();
}
else
{
    builder.Services.AddSingleton<IDomainEventDispatcher, NoOpDomainEventDispatcher>();
}

builder.Services.AddSingleton<IKpiRepository>(_ => new PostgresKpiRepository(connectionString));
builder.Services.AddSingleton<IShiftBoardCache>(_ => new ShiftBoardCache());
builder.Services.AddSingleton<KpiEngineService>(services => new KpiEngineService(
    services.GetRequiredService<IKpiRepository>(),
    services.GetRequiredService<IShiftBoardCache>(),
    services.GetRequiredService<FactoryProfile>(),
    services.GetRequiredService<IPalletFlowPolicy>(),
    services.GetRequiredService<IDefectDispositionPolicy>(),
    services.GetRequiredService<IDomainEventDispatcher>()));
builder.Services.AddSingleton<BluetoothTsplPrinterService>();
builder.Services.AddSingleton<IPaceLimiter>(_ => new SlidingWindowPaceLimiter(new PaceLimiterOptions(
    TimeSpan.FromSeconds(minIntervalSeconds),
    maxScansPerWindow,
    TimeSpan.FromSeconds(windowSeconds))));
builder.Services.AddSingleton<IAuxiliaryTimeBoxPolicy>(_ =>
    string.Equals(timeBoxMode, "fixed_minutes", StringComparison.OrdinalIgnoreCase)
        ? new FixedMinutesTimeBoxPolicy(fixedMinutes)
        : new ShiftRatioTimeBoxPolicy(shiftRatio));
builder.Services.AddSingleton<ScanIngestionService>(services => new ScanIngestionService(
    services.GetRequiredService<KpiEngineService>(),
    services.GetRequiredService<IPaceLimiter>(),
    TimeProvider.System,
    services.GetRequiredService<IScanRulePolicy>(),
    services.GetRequiredService<FactoryProfile>()));
builder.Services.AddHostedService<ShiftCacheWarmUpHostedService>();
builder.Services.AddSignalR();

var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();

app.MapHub<KpiBoardHub>("/hubs/kpi-board");

app.MapGet("/api/health", (
    IShiftBoardCache cache,
    IAuxiliaryTimeBoxPolicy timeBoxPolicy,
    FactoryProfile profile,
    IKpiPayPolicy payPolicy,
    IShiftTimePolicy shiftTimePolicy,
    IDefectDispositionPolicy defectPolicy,
    IPalletFlowPolicy palletFlowPolicy,
    IScanRulePolicy scanRulePolicy) =>
    Results.Ok(new
    {
        status = "ok",
        activeShiftId = cache.ActiveShiftId,
        timeBoxPolicy = timeBoxPolicy.PolicyName,
        factoryPreset = profile.PresetName,
        policies = new
        {
            pay = payPolicy.PolicyName,
            shiftTime = shiftTimePolicy.PolicyName,
            defect = defectPolicy.PolicyName,
            palletFlow = palletFlowPolicy.PolicyName,
            scanRule = scanRulePolicy.PolicyName
        }
    }));

app.MapGet("/api/factory/profile", (FactoryProfile profile) => Results.Ok(profile));

app.MapGet("/api/board", async (
    IKpiRepository repository,
    IShiftBoardCache cache,
    KpiMultiplierPolicy multiplierPolicy,
    IKpiPayPolicy payPolicy,
    IShiftTimePolicy shiftTimePolicy,
    CancellationToken cancellationToken) =>
{
    var context = await LoadShiftContextAsync(repository, cache, multiplierPolicy, cancellationToken);
    var salesSummary = await repository.GetSalesSummaryAsync(context.ActiveShift.Id, cancellationToken);
    var employeeById = context.Employees.ToDictionary(employee => employee.Id);

    var rows = new List<BoardRowDto>();
    foreach (var employeeEntry in context.Snapshot)
    {
        if (!employeeById.TryGetValue(employeeEntry.Key, out var employee))
        {
            continue;
        }

        foreach (var operationEntry in employeeEntry.Value)
        {
            if (!context.OperationById.TryGetValue(operationEntry.Key, out var operation))
            {
                continue;
            }

            var stats = operationEntry.Value;
            var kpi = KpiCalculator.Calculate(stats, operation, context.HoursWorked);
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

    var employeeSummaries = BuildEmployeePayrollRows(
        context.ActiveShift,
        context.Employees,
        context.OperationById,
        context.Snapshot,
        context.AuxiliaryLogs,
        context.Attendance,
        context.DowntimeLogs,
        context.NowUtc,
        multiplierPolicy,
        payPolicy,
        shiftTimePolicy,
        baseHourlyRate: null);

    return Results.Ok(new ShiftBoardResponse(context.ActiveShift, orderedRows, salesSummary, employeeSummaries));
});

app.MapPost("/api/auth/verify", (
    HttpContext httpContext,
    VerifyRolePinRequest request,
    RoleAuthHelper roleAuth,
    PinAuthRateLimiter rateLimiter) =>
{
    var requiredRole = string.IsNullOrWhiteSpace(request.RequiredRole)
        ? SystemRoles.Supervisor
        : request.RequiredRole.Trim().ToLowerInvariant();
    if (requiredRole is not (SystemRoles.Supervisor or SystemRoles.Admin))
    {
        return Results.BadRequest(new { error = "Некоректна роль для перевірки." });
    }

    var decision = roleAuth.VerifyPin(httpContext, request.Pin, requiredRole, rateLimiter);
    if (!decision.Allowed)
    {
        return decision.ErrorResult!;
    }

    return Results.Ok(new { authorized = true, role = decision.ResolvedRole });
});

app.MapPost("/api/supervisor/verify", (
    HttpContext httpContext,
    VerifySupervisorPinRequest request,
    RoleAuthHelper roleAuth,
    PinAuthRateLimiter rateLimiter) =>
{
    var decision = roleAuth.VerifyPin(httpContext, request.Pin, SystemRoles.Supervisor, rateLimiter);
    if (!decision.Allowed)
    {
        return decision.ErrorResult!;
    }

    return Results.Ok(new { authorized = true, role = decision.ResolvedRole });
});

app.MapGet("/api/supervisor/employees", async (
    HttpContext httpContext,
    RoleAuthHelper roleAuth,
    PinAuthRateLimiter rateLimiter,
    IKpiRepository repository,
    CancellationToken cancellationToken) =>
{
    var decision = roleAuth.Authorize(httpContext, SystemRoles.Supervisor, rateLimiter);
    if (!decision.Allowed)
    {
        return decision.ErrorResult!;
    }

    return Results.Ok(await repository.GetEmployeesAsync(cancellationToken));
});

app.MapGet("/api/analytics/shift", async (
    HttpContext httpContext,
    RoleAuthHelper roleAuth,
    PinAuthRateLimiter rateLimiter,
    IKpiRepository repository,
    IShiftBoardCache cache,
    KpiMultiplierPolicy multiplierPolicy,
    IKpiPayPolicy payPolicy,
    IShiftTimePolicy shiftTimePolicy,
    CancellationToken cancellationToken) =>
{
    var decision = roleAuth.Authorize(httpContext, SystemRoles.Supervisor, rateLimiter);
    if (!decision.Allowed)
    {
        return decision.ErrorResult!;
    }

    var activeShiftTask = repository.GetActiveShiftAsync(cancellationToken);
    var employeesTask = repository.GetEmployeesAsync(cancellationToken);
    var operationsTask = repository.GetOperationsAsync(cancellationToken);
    var palletStatusesTask = repository.GetPalletStatusSummaryAsync(cancellationToken);
    await Task.WhenAll(activeShiftTask, employeesTask, operationsTask, palletStatusesTask);

    var activeShift = activeShiftTask.Result;
    var employees = employeesTask.Result;
    var operations = operationsTask.Result;
    var palletStatuses = palletStatusesTask.Result;

    var auxiliaryLogsTask = repository.GetShiftAuxiliaryLogsAsync(activeShift.Id, cancellationToken: cancellationToken);
    var attendanceTask = repository.GetShiftAttendanceAsync(activeShift.Id, cancellationToken);
    var downtimeLogsTask = repository.GetShiftDowntimeLogsAsync(activeShift.Id, cancellationToken);
    var hourlyBucketsTask = repository.GetShiftHourlyStatsAsync(activeShift.Id, cancellationToken);
    var salesSummaryTask = repository.GetSalesSummaryAsync(activeShift.Id, cancellationToken);
    await Task.WhenAll(auxiliaryLogsTask, attendanceTask, downtimeLogsTask, hourlyBucketsTask, salesSummaryTask);

    var auxiliaryLogs = auxiliaryLogsTask.Result;
    var attendance = attendanceTask.Result;
    var downtimeLogs = downtimeLogsTask.Result;
    var hourlyBuckets = hourlyBucketsTask.Result;
    var salesSummary = salesSummaryTask.Result;

    var nowUtc = DateTimeOffset.UtcNow;
    var operationById = operations.ToDictionary(operation => operation.Id);
    var snapshot = cache.GetBoardSnapshot();
    var hoursWorked = EarnedHoursCalculator.CalculateElapsedShiftHours(
        activeShift.StartedAt,
        nowUtc,
        multiplierPolicy.StandardShiftHours);

    var employeePerformance = BuildEmployeePayrollRows(
        activeShift,
        employees,
        operationById,
        snapshot,
        auxiliaryLogs,
        attendance,
        downtimeLogs,
        nowUtc,
        multiplierPolicy,
        payPolicy,
        shiftTimePolicy,
        baseHourlyRate: null);

    var opTotals = new Dictionary<int, (decimal GoodQty, decimal DefectQty, int PalletsCount)>();
    foreach (var employeeEntry in snapshot)
    {
        foreach (var operationEntry in employeeEntry.Value)
        {
            if (!operationById.ContainsKey(operationEntry.Key))
            {
                continue;
            }

            var current = opTotals.TryGetValue(operationEntry.Key, out var existing)
                ? existing
                : (0m, 0m, 0);
            opTotals[operationEntry.Key] = (
                current.Item1 + operationEntry.Value.GoodQty,
                current.Item2 + operationEntry.Value.DefectQty,
                current.Item3 + operationEntry.Value.PalletsCount);
        }
    }

    var totalGoodQty = 0m;
    var totalDefectQty = 0m;
    var operationBreakdown = new List<OperationThroughputDto>();
    foreach (var operation in operations.Where(operation => operation.IsActive).OrderBy(operation => operation.SequenceOrder))
    {
        var stats = opTotals.TryGetValue(operation.Id, out var found) ? found : (0m, 0m, 0);
        totalGoodQty += stats.Item1;
        totalDefectQty += stats.Item2;
        operationBreakdown.Add(new OperationThroughputDto(
            operation.Id,
            operation.Code,
            operation.Name,
            stats.Item1,
            stats.Item2,
            stats.Item3));
    }

    var totalQty = totalGoodQty + totalDefectQty;
    var overallQualityFactor = totalQty > 0m ? Math.Round(totalGoodQty / totalQty, 4) : 1m;

    var earnedHoursSum = 0m;
    var efficiencySum = 0m;
    foreach (var item in employeePerformance)
    {
        earnedHoursSum += item.Summary.EarnedHours;
        efficiencySum += item.Summary.ShiftEfficiency;
    }

    var totalEarnedHours = Math.Round(earnedHoursSum, 2);
    var overallEfficiency = employeePerformance.Count > 0
        ? Math.Round(efficiencySum / employeePerformance.Count, 4)
        : 0m;

    return Results.Ok(new ShiftAnalyticsResponse(
        activeShift,
        hoursWorked,
        multiplierPolicy.StandardShiftHours,
        overallEfficiency,
        overallQualityFactor,
        totalGoodQty,
        totalDefectQty,
        totalEarnedHours,
        employeePerformance.Count,
        palletStatuses,
        hourlyBuckets,
        operationBreakdown,
        employeePerformance,
        salesSummary));
});

app.MapGet("/api/payroll/shift", async (
    HttpContext httpContext,
    RoleAuthHelper roleAuth,
    PinAuthRateLimiter rateLimiter,
    decimal? baseHourlyRate,
    IKpiRepository repository,
    IShiftBoardCache cache,
    KpiMultiplierPolicy multiplierPolicy,
    IKpiPayPolicy payPolicy,
    IShiftTimePolicy shiftTimePolicy,
    IAuxiliaryTimeBoxPolicy timeBoxPolicy,
    CancellationToken cancellationToken) =>
{
    var decision = roleAuth.Authorize(httpContext, SystemRoles.Admin, rateLimiter);
    if (!decision.Allowed)
    {
        return decision.ErrorResult!;
    }

    if (baseHourlyRate.HasValue && baseHourlyRate.Value < 0m)
    {
        return Results.BadRequest(new { error = "baseHourlyRate не може бути від'ємним." });
    }

    var context = await LoadShiftContextAsync(repository, cache, multiplierPolicy, cancellationToken);
    var payrollRows = BuildEmployeePayrollRows(
        context.ActiveShift,
        context.Employees,
        context.OperationById,
        context.Snapshot,
        context.AuxiliaryLogs,
        context.Attendance,
        context.DowntimeLogs,
        context.NowUtc,
        multiplierPolicy,
        payPolicy,
        shiftTimePolicy,
        baseHourlyRate);

    return Results.Ok(new ShiftPayrollResponse(
        context.ActiveShift,
        timeBoxPolicy.PolicyName,
        timeBoxPolicy.GetAllowedAutoMinutes(multiplierPolicy.StandardShiftHours),
        payrollRows));
});

app.MapGet("/api/auxiliary/tasks", async (IKpiRepository repository, CancellationToken cancellationToken) =>
    Results.Ok(await repository.GetAuxiliaryTasksAsync(cancellationToken)));

app.MapGet("/api/auxiliary/logs", async (
    int? shiftId,
    int? employeeId,
    IKpiRepository repository,
    CancellationToken cancellationToken) =>
{
    var targetShiftId = shiftId ?? (await repository.GetActiveShiftAsync(cancellationToken)).Id;
    var logs = await repository.GetShiftAuxiliaryLogsAsync(targetShiftId, employeeId, cancellationToken);
    return Results.Ok(logs);
});

app.MapPost("/api/auxiliary/start", async (
    StartAuxiliaryRequest request,
    IKpiRepository repository,
    IHubContext<KpiBoardHub> hubContext,
    CancellationToken cancellationToken) =>
{
    if (string.IsNullOrWhiteSpace(request.BadgeCode) || string.IsNullOrWhiteSpace(request.TaskCode))
    {
        return Results.BadRequest(new { error = "BadgeCode та TaskCode є обов'язковими." });
    }

    if (!IsValidWorkerCredential(request.BadgeCode, requireQrToken))
    {
        return ForbiddenWorkerCredentialResult();
    }

    var shift = await repository.GetActiveShiftAsync(cancellationToken);
    var employee = await repository.GetEmployeeByBadgeAsync(request.BadgeCode, cancellationToken);
    if (employee is null || !employee.IsActive)
    {
        return Results.NotFound(new { error = $"Робітника {request.BadgeCode} не знайдено." });
    }

    var task = await repository.GetAuxiliaryTaskByCodeAsync(request.TaskCode, cancellationToken);
    if (task is null || !task.IsActive)
    {
        return Results.NotFound(new { error = $"Допоміжну задачу {request.TaskCode} не знайдено." });
    }

    if (task.IsMicroTask)
    {
        return Results.BadRequest(new { error = "Мікро-задачі фіксуються через /api/auxiliary/micro-task." });
    }

    var existingActive = await repository.GetActiveAuxiliarySessionAsync(shift.Id, employee.Id, cancellationToken);
    if (existingActive is not null)
    {
        return Results.Conflict(new { error = $"У працівника {employee.BadgeCode} вже є активна сесія (ID={existingActive.Id})." });
    }

    try
    {
        var started = await repository.StartAuxiliarySessionAsync(shift.Id, employee.Id, task.Id, DateTimeOffset.UtcNow, cancellationToken);
        await hubContext.Clients.All.SendAsync("AuxiliaryUpdated", started, cancellationToken);
        return Results.Ok(started);
    }
    catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
    {
        return Results.Conflict(new { error = $"У працівника {employee.BadgeCode} вже є активна сесія." });
    }
});

app.MapPost("/api/auxiliary/stop", async (
    StopAuxiliaryRequest request,
    IKpiRepository repository,
    IAuxiliaryTimeBoxPolicy timeBoxPolicy,
    KpiMultiplierPolicy multiplierPolicy,
    IHubContext<KpiBoardHub> hubContext,
    CancellationToken cancellationToken) =>
{
    if (string.IsNullOrWhiteSpace(request.BadgeCode))
    {
        return Results.BadRequest(new { error = "BadgeCode є обов'язковим." });
    }

    if (!IsValidWorkerCredential(request.BadgeCode, requireQrToken))
    {
        return ForbiddenWorkerCredentialResult();
    }

    var shift = await repository.GetActiveShiftAsync(cancellationToken);
    var employee = await repository.GetEmployeeByBadgeAsync(request.BadgeCode, cancellationToken);
    if (employee is null || !employee.IsActive)
    {
        return Results.NotFound(new { error = $"Робітника {request.BadgeCode} не знайдено." });
    }

    var result = await repository.CompleteAuxiliarySessionAtomicAsync(
        shift.Id,
        employee.Id,
        DateTimeOffset.UtcNow,
        multiplierPolicy.StandardShiftHours,
        timeBoxPolicy,
        cancellationToken);

    if (result.Log is null)
    {
        return result.ErrorCode == "ALREADY_COMPLETED"
            ? Results.Conflict(new { error = result.ErrorMessage })
            : Results.NotFound(new { error = result.ErrorMessage });
    }

    await hubContext.Clients.All.SendAsync("AuxiliaryUpdated", result.Log, cancellationToken);
    return Results.Ok(result.Log);
});

app.MapPost("/api/auxiliary/micro-task", async (
    MicroTaskRequest request,
    IKpiRepository repository,
    IPaceLimiter paceLimiter,
    IAuxiliaryTimeBoxPolicy timeBoxPolicy,
    KpiMultiplierPolicy multiplierPolicy,
    IHubContext<KpiBoardHub> hubContext,
    CancellationToken cancellationToken) =>
{
    if (string.IsNullOrWhiteSpace(request.BadgeCode) || string.IsNullOrWhiteSpace(request.TaskCode))
    {
        return Results.BadRequest(new { error = "BadgeCode та TaskCode є обов'язковими." });
    }

    if (!IsValidWorkerCredential(request.BadgeCode, requireQrToken))
    {
        return ForbiddenWorkerCredentialResult();
    }

    var shift = await repository.GetActiveShiftAsync(cancellationToken);
    var employee = await repository.GetEmployeeByBadgeAsync(request.BadgeCode, cancellationToken);
    if (employee is null || !employee.IsActive)
    {
        return Results.NotFound(new { error = $"Робітника {request.BadgeCode} не знайдено." });
    }

    var task = await repository.GetAuxiliaryTaskByCodeAsync(request.TaskCode, cancellationToken);
    if (task is null || !task.IsActive)
    {
        return Results.NotFound(new { error = $"Допоміжну задачу {request.TaskCode} не знайдено." });
    }

    if (!task.IsMicroTask)
    {
        return Results.BadRequest(new { error = "Ця задача виконується у режимі Start/Stop сесії." });
    }

    var auxPaceKey = $"AUX:{employee.Id}";
    var nowUtc = DateTimeOffset.UtcNow;
    var paceResult = paceLimiter.TryAcquire(auxPaceKey, nowUtc);
    if (!paceResult.IsAllowed)
    {
        return Results.Json(
            new { error = paceResult.RejectionReason, errorCode = paceResult.RejectionCode },
            statusCode: StatusCodes.Status429TooManyRequests);
    }

    AuxiliaryOperationResult result;
    try
    {
        result = await repository.RecordMicroTaskAtomicAsync(
            shift.Id,
            employee.Id,
            task,
            nowUtc,
            multiplierPolicy.StandardShiftHours,
            timeBoxPolicy,
            cancellationToken);
    }
    catch
    {
        paceLimiter.ReleaseAttempt(auxPaceKey, nowUtc);
        throw;
    }

    if (result.Log is null)
    {
        paceLimiter.ReleaseAttempt(auxPaceKey, nowUtc);
        return Results.Conflict(new { error = result.ErrorMessage, errorCode = result.ErrorCode });
    }

    await hubContext.Clients.All.SendAsync("AuxiliaryUpdated", result.Log, cancellationToken);
    return Results.Ok(result.Log);
});

app.MapPost("/api/auxiliary/{id:long}/approve", async (
    HttpContext httpContext,
    RoleAuthHelper roleAuth,
    PinAuthRateLimiter rateLimiter,
    long id,
    ApproveAuxiliaryRequest request,
    IKpiRepository repository,
    IHubContext<KpiBoardHub> hubContext,
    CancellationToken cancellationToken) =>
{
    var decision = roleAuth.Authorize(httpContext, SystemRoles.Supervisor, rateLimiter);
    if (!decision.Allowed)
    {
        return decision.ErrorResult!;
    }

    if (string.IsNullOrWhiteSpace(request.ApprovedBy))
    {
        return Results.BadRequest(new { error = "ApprovedBy є обов'язковим." });
    }

    var newStatus = request.Approve ? "approved" : "rejected";
    var updated = await repository.UpdateAuxiliaryLogStatusAsync(id, newStatus, request.ApprovedBy, cancellationToken);
    if (updated is null)
    {
        var existing = await repository.GetAuxiliaryLogByIdAsync(id, cancellationToken);
        return existing is null
            ? Results.NotFound(new { error = $"Запис допоміжної задачі {id} не знайдено." })
            : Results.Conflict(new { error = "Можна підтвердити або відхилити лише запис у статусі pending_approval." });
    }

    await hubContext.Clients.All.SendAsync("AuxiliaryUpdated", updated, cancellationToken);
    return Results.Ok(updated);
});

app.MapPost("/api/scans", async (
    ScanHttpRequest request,
    ScanIngestionService ingestionService,
    KpiEngineService engineService,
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

    if (!IsValidWorkerCredential(request.BadgeCode, requireQrToken))
    {
        return Results.Json(
            new ScanOutcome(
                false,
                "INVALID_CREDENTIAL",
                "Для сканування потрібен персональний QR-бейдж (KPIW:...).",
                null,
                null,
                null),
            statusCode: StatusCodes.Status403Forbidden);
    }

    var command = new PalletScanCommand(
        request.BadgeCode,
        request.OperationCode,
        request.PalletQrCode,
        request.DefectQty,
        request.GoodQty,
        DefectReasonCode: request.DefectReasonCode);

    var outcome = await ingestionService.IngestPalletScanAsync(command, cancellationToken);
    if (!outcome.Success)
    {
        return outcome.ErrorCode switch
        {
            "PACE_TOO_FAST" or "PACE_WINDOW_EXCEEDED" =>
                Results.Json(outcome, statusCode: StatusCodes.Status429TooManyRequests),
            "DUPLICATE_SCAN" or "ACTIVE_AUX_SESSION" or "PALLET_CLOSED" or "ROUTE_VIOLATION" =>
                Results.Conflict(outcome),
            "NOT_FOUND" => Results.NotFound(outcome),
            _ => Results.BadRequest(outcome)
        };
    }

    var employee = await engineService.ResolveEmployeeAsync(request.BadgeCode, cancellationToken);
    var notification = new BoardUpdateNotification(
        cache.ActiveShiftId,
        employee?.BadgeCode ?? request.BadgeCode.Trim(),
        request.OperationCode.Trim(),
        request.PalletQrCode.Trim(),
        outcome);

    await hubContext.Clients.All.SendAsync("ScanRecorded", notification, cancellationToken);
    return Results.Ok(outcome);
});

app.MapGet("/api/scans/recent", async (
    HttpContext httpContext,
    RoleAuthHelper roleAuth,
    PinAuthRateLimiter rateLimiter,
    int? limit,
    IKpiRepository repository,
    CancellationToken cancellationToken) =>
{
    var decision = roleAuth.Authorize(httpContext, SystemRoles.Supervisor, rateLimiter);
    if (!decision.Allowed)
    {
        return decision.ErrorResult!;
    }

    var activeShift = await repository.GetActiveShiftAsync(cancellationToken);
    var clampedLimit = Math.Clamp(limit ?? 50, 1, 200);
    var scans = await repository.GetRecentShiftScansAsync(activeShift.Id, clampedLimit, cancellationToken);
    return Results.Ok(scans);
});

app.MapPost("/api/scans/{id:long}/reverse", async (
    HttpContext httpContext,
    RoleAuthHelper roleAuth,
    PinAuthRateLimiter rateLimiter,
    long id,
    ReverseScanRequest request,
    FactoryProfile profile,
    KpiEngineService engineService,
    IHubContext<KpiBoardHub> hubContext,
    CancellationToken cancellationToken) =>
{
    var decision = roleAuth.Authorize(httpContext, SystemRoles.Supervisor, rateLimiter);
    if (!decision.Allowed)
    {
        return decision.ErrorResult!;
    }

    if (!profile.EnableScanReversal)
    {
        return Results.Json(
            new { error = "Скасування сканувань вимкнено профілем підприємства.", errorCode = "FEATURE_DISABLED" },
            statusCode: StatusCodes.Status403Forbidden);
    }

    if (string.IsNullOrWhiteSpace(request.ReasonCode) || string.IsNullOrWhiteSpace(request.ReversedBy))
    {
        return Results.BadRequest(new { error = "ReasonCode та ReversedBy є обов'язковими." });
    }

    var result = await engineService.ReverseScanAsync(id, request.ReversedBy, request.ReasonCode, cancellationToken);
    if (!result.Success)
    {
        return result.ErrorCode switch
        {
            "NOT_FOUND" => Results.NotFound(new { error = result.ErrorMessage, errorCode = result.ErrorCode }),
            "ALREADY_REVERSED" or "SALE_IMMUTABLE" or "NOT_REVERSIBLE" =>
                Results.Conflict(new { error = result.ErrorMessage, errorCode = result.ErrorCode }),
            _ => Results.BadRequest(new { error = result.ErrorMessage, errorCode = result.ErrorCode })
        };
    }

    await hubContext.Clients.All.SendAsync(
        "FactoryUpdated",
        new { kind = "scan_reversed", scanEventId = id },
        cancellationToken);

    return Results.Ok(result);
});

app.MapGet("/api/attendance/shift", async (
    HttpContext httpContext,
    RoleAuthHelper roleAuth,
    PinAuthRateLimiter rateLimiter,
    IKpiRepository repository,
    CancellationToken cancellationToken) =>
{
    var decision = roleAuth.Authorize(httpContext, SystemRoles.Supervisor, rateLimiter);
    if (!decision.Allowed)
    {
        return decision.ErrorResult!;
    }

    var activeShift = await repository.GetActiveShiftAsync(cancellationToken);
    return Results.Ok(await repository.GetShiftAttendanceAsync(activeShift.Id, cancellationToken));
});

app.MapPost("/api/attendance/check-in", async (
    AttendanceBadgeRequest request,
    FactoryProfile profile,
    IKpiRepository repository,
    CancellationToken cancellationToken) =>
{
    if (!profile.EnablePersonalCheckIn)
    {
        return Results.Json(
            new { error = "Персональний check-in вимкнено профілем підприємства.", errorCode = "FEATURE_DISABLED" },
            statusCode: StatusCodes.Status403Forbidden);
    }

    if (string.IsNullOrWhiteSpace(request.BadgeCode))
    {
        return Results.BadRequest(new { error = "BadgeCode є обов'язковим." });
    }

    if (!IsValidWorkerCredential(request.BadgeCode, requireQrToken))
    {
        return ForbiddenWorkerCredentialResult();
    }

    var shift = await repository.GetActiveShiftAsync(cancellationToken);
    var employee = await repository.GetEmployeeByBadgeAsync(request.BadgeCode, cancellationToken);
    if (employee is null || !employee.IsActive)
    {
        return Results.NotFound(new { error = $"Робітника {request.BadgeCode} не знайдено." });
    }

    var attendance = await repository.CheckInEmployeeAsync(shift.Id, employee.Id, DateTimeOffset.UtcNow, cancellationToken);
    return Results.Ok(attendance);
});

app.MapPost("/api/attendance/check-out", async (
    AttendanceBadgeRequest request,
    FactoryProfile profile,
    IKpiRepository repository,
    CancellationToken cancellationToken) =>
{
    if (!profile.EnablePersonalCheckIn)
    {
        return Results.Json(
            new { error = "Персональний check-out вимкнено профілем підприємства.", errorCode = "FEATURE_DISABLED" },
            statusCode: StatusCodes.Status403Forbidden);
    }

    if (string.IsNullOrWhiteSpace(request.BadgeCode))
    {
        return Results.BadRequest(new { error = "BadgeCode є обов'язковим." });
    }

    if (!IsValidWorkerCredential(request.BadgeCode, requireQrToken))
    {
        return ForbiddenWorkerCredentialResult();
    }

    var shift = await repository.GetActiveShiftAsync(cancellationToken);
    var employee = await repository.GetEmployeeByBadgeAsync(request.BadgeCode, cancellationToken);
    if (employee is null || !employee.IsActive)
    {
        return Results.NotFound(new { error = $"Робітника {request.BadgeCode} не знайдено." });
    }

    var attendance = await repository.CheckOutEmployeeAsync(shift.Id, employee.Id, DateTimeOffset.UtcNow, cancellationToken);
    return attendance is null
        ? Results.NotFound(new { error = $"Для робітника {employee.BadgeCode} немає активного check-in у поточній зміні." })
        : Results.Ok(attendance);
});

app.MapGet("/api/downtime/active", async (
    IKpiRepository repository,
    CancellationToken cancellationToken) =>
{
    var activeShift = await repository.GetActiveShiftAsync(cancellationToken);
    return Results.Ok(await repository.GetActiveDowntimeAsync(activeShift.Id, cancellationToken));
});

app.MapGet("/api/downtime/shift", async (
    HttpContext httpContext,
    RoleAuthHelper roleAuth,
    PinAuthRateLimiter rateLimiter,
    IKpiRepository repository,
    CancellationToken cancellationToken) =>
{
    var decision = roleAuth.Authorize(httpContext, SystemRoles.Supervisor, rateLimiter);
    if (!decision.Allowed)
    {
        return decision.ErrorResult!;
    }

    var activeShift = await repository.GetActiveShiftAsync(cancellationToken);
    return Results.Ok(await repository.GetShiftDowntimeLogsAsync(activeShift.Id, cancellationToken));
});

app.MapPost("/api/downtime/start", async (
    HttpContext httpContext,
    RoleAuthHelper roleAuth,
    PinAuthRateLimiter rateLimiter,
    StartDowntimeRequest request,
    FactoryProfile profile,
    IKpiRepository repository,
    IDomainEventDispatcher eventDispatcher,
    IHubContext<KpiBoardHub> hubContext,
    CancellationToken cancellationToken) =>
{
    var decision = roleAuth.Authorize(httpContext, SystemRoles.Supervisor, rateLimiter);
    if (!decision.Allowed)
    {
        return decision.ErrorResult!;
    }

    if (!profile.EnableShopDowntime)
    {
        return Results.Json(
            new { error = "Облік простоїв цеху вимкнено профілем підприємства.", errorCode = "FEATURE_DISABLED" },
            statusCode: StatusCodes.Status403Forbidden);
    }

    if (string.IsNullOrWhiteSpace(request.ReasonCode) ||
        string.IsNullOrWhiteSpace(request.ReasonText) ||
        string.IsNullOrWhiteSpace(request.StartedBy))
    {
        return Results.BadRequest(new { error = "ReasonCode, ReasonText та StartedBy є обов'язковими." });
    }

    var activeShift = await repository.GetActiveShiftAsync(cancellationToken);
    var startedAtUtc = DateTimeOffset.UtcNow;

    try
    {
        var created = await repository.StartDowntimeAsync(
            activeShift.Id,
            request.WorkstationTypeId,
            request.ReasonCode,
            request.ReasonText,
            request.StartedBy,
            startedAtUtc,
            cancellationToken);

        await eventDispatcher.DispatchAsync(
            new FactoryDomainEvent(
                "DowntimeStarted",
                startedAtUtc,
                activeShift.Id,
                new Dictionary<string, object?>
                {
                    ["downtimeId"] = created.Id,
                    ["workstationTypeId"] = created.WorkstationTypeId,
                    ["reasonCode"] = created.ReasonCode,
                    ["reasonText"] = created.ReasonText,
                    ["startedBy"] = created.StartedBy
                }),
            cancellationToken);

        await hubContext.Clients.All.SendAsync(
            "FactoryUpdated",
            new { kind = "downtime_started", downtimeId = created.Id },
            cancellationToken);

        return Results.Created($"/api/downtime/{created.Id}", created);
    }
    catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.ForeignKeyViolation)
    {
        return Results.BadRequest(new { error = "Вказаний тип робочого місця не знайдено." });
    }
});

app.MapPost("/api/downtime/{id:long}/stop", async (
    HttpContext httpContext,
    RoleAuthHelper roleAuth,
    PinAuthRateLimiter rateLimiter,
    long id,
    StopDowntimeRequest request,
    FactoryProfile profile,
    IKpiRepository repository,
    IDomainEventDispatcher eventDispatcher,
    IHubContext<KpiBoardHub> hubContext,
    CancellationToken cancellationToken) =>
{
    var decision = roleAuth.Authorize(httpContext, SystemRoles.Supervisor, rateLimiter);
    if (!decision.Allowed)
    {
        return decision.ErrorResult!;
    }

    if (!profile.EnableShopDowntime)
    {
        return Results.Json(
            new { error = "Облік простоїв цеху вимкнено профілем підприємства.", errorCode = "FEATURE_DISABLED" },
            statusCode: StatusCodes.Status403Forbidden);
    }

    if (string.IsNullOrWhiteSpace(request.EndedBy))
    {
        return Results.BadRequest(new { error = "EndedBy є обов'язковим." });
    }

    var endedAtUtc = DateTimeOffset.UtcNow;
    var stopped = await repository.StopDowntimeAsync(id, request.EndedBy, endedAtUtc, cancellationToken);
    if (stopped is null)
    {
        return Results.NotFound(new { error = $"Активний запис простою #{id} не знайдено." });
    }

    await eventDispatcher.DispatchAsync(
        new FactoryDomainEvent(
            "DowntimeStopped",
            endedAtUtc,
            stopped.ShiftId,
            new Dictionary<string, object?>
            {
                ["downtimeId"] = stopped.Id,
                ["endedBy"] = stopped.EndedBy,
                ["endedAt"] = stopped.EndedAt
            }),
        cancellationToken);

    await hubContext.Clients.All.SendAsync(
        "FactoryUpdated",
        new { kind = "downtime_stopped", downtimeId = stopped.Id },
        cancellationToken);

    return Results.Ok(stopped);
});

app.MapGet("/api/rework/queue", async (
    HttpContext httpContext,
    RoleAuthHelper roleAuth,
    PinAuthRateLimiter rateLimiter,
    string? status,
    IKpiRepository repository,
    CancellationToken cancellationToken) =>
{
    var decision = roleAuth.Authorize(httpContext, SystemRoles.Supervisor, rateLimiter);
    if (!decision.Allowed)
    {
        return decision.ErrorResult!;
    }

    var effectiveStatus = string.IsNullOrWhiteSpace(status) ? "pending" : status;
    return Results.Ok(await repository.GetReworkQueueAsync(effectiveStatus, cancellationToken));
});

app.MapPost("/api/rework/{id:long}/resolve", async (
    HttpContext httpContext,
    RoleAuthHelper roleAuth,
    PinAuthRateLimiter rateLimiter,
    long id,
    ResolveReworkRequest request,
    FactoryProfile profile,
    IKpiRepository repository,
    IHubContext<KpiBoardHub> hubContext,
    CancellationToken cancellationToken) =>
{
    var decision = roleAuth.Authorize(httpContext, SystemRoles.Supervisor, rateLimiter);
    if (!decision.Allowed)
    {
        return decision.ErrorResult!;
    }

    if (!profile.EnableRework)
    {
        return Results.Json(
            new { error = "Черга доробки вимкнена профілем підприємства.", errorCode = "FEATURE_DISABLED" },
            statusCode: StatusCodes.Status403Forbidden);
    }

    if (string.IsNullOrWhiteSpace(request.ResolvedBy))
    {
        return Results.BadRequest(new { error = "ResolvedBy є обов'язковим." });
    }

    var result = await repository.ResolveReworkItemAtomicAsync(
        id,
        request.Repaired,
        request.ResolvedBy,
        DateTimeOffset.UtcNow,
        cancellationToken);

    if (!result.Success)
    {
        return result.ErrorCode switch
        {
            "NOT_FOUND" => Results.NotFound(new { error = result.ErrorMessage, errorCode = result.ErrorCode }),
            "ALREADY_RESOLVED" or "SALE_IMMUTABLE" =>
                Results.Conflict(new { error = result.ErrorMessage, errorCode = result.ErrorCode }),
            _ => Results.BadRequest(new { error = result.ErrorMessage, errorCode = result.ErrorCode })
        };
    }

    await hubContext.Clients.All.SendAsync(
        "FactoryUpdated",
        new { kind = "rework_resolved", reworkId = id, repaired = request.Repaired },
        cancellationToken);

    return Results.Ok(result);
});

app.MapGet("/api/employees", async (IKpiRepository repository, CancellationToken cancellationToken) =>
{
    var employees = await repository.GetEmployeesAsync(cancellationToken);
    return Results.Ok(employees.Select(ToPublicEmployee));
});

app.MapGet("/api/employees/resolve", async (
    string? code,
    IKpiRepository repository,
    CancellationToken cancellationToken) =>
{
    if (string.IsNullOrWhiteSpace(code))
    {
        return Results.BadRequest(new { error = "Параметр code є обов'язковим." });
    }

    if (requireQrToken && !WorkerQrTokenGenerator.IsWorkerQrToken(code))
    {
        return Results.Json(
            new { error = "Потрібен персональний QR-бейдж (KPIW:...)." },
            statusCode: StatusCodes.Status403Forbidden);
    }

    var employee = await repository.GetEmployeeByBadgeAsync(code, cancellationToken);
    return employee is null || !employee.IsActive
        ? Results.NotFound(new { error = "Бейдж не знайдено або працівник неактивний." })
        : Results.Ok(ToPublicEmployee(employee));
});

app.MapPost("/api/employees/{id:int}/regenerate-qr", async (
    HttpContext httpContext,
    RoleAuthHelper roleAuth,
    PinAuthRateLimiter rateLimiter,
    int id,
    IKpiRepository repository,
    CancellationToken cancellationToken) =>
{
    var decision = roleAuth.Authorize(httpContext, SystemRoles.Admin, rateLimiter);
    if (!decision.Allowed)
    {
        return decision.ErrorResult!;
    }

    var employees = await repository.GetEmployeesAsync(cancellationToken);
    var existing = employees.FirstOrDefault(item => item.Id == id);
    if (existing is null)
    {
        return Results.NotFound(new { error = $"Робітника з ID {id} не знайдено." });
    }

    var newToken = WorkerQrTokenGenerator.Generate(existing.BadgeCode);
    var updated = await repository.RegenerateEmployeeQrTokenAsync(id, newToken, cancellationToken);
    return updated is null
        ? Results.NotFound(new { error = $"Робітника з ID {id} не знайдено." })
        : Results.Ok(updated);
});

app.MapPatch("/api/employees/{id:int}/role", async (
    HttpContext httpContext,
    RoleAuthHelper roleAuth,
    PinAuthRateLimiter rateLimiter,
    int id,
    UpdateEmployeeRoleRequest request,
    IKpiRepository repository,
    CancellationToken cancellationToken) =>
{
    var decision = roleAuth.Authorize(httpContext, SystemRoles.Admin, rateLimiter);
    if (!decision.Allowed)
    {
        return decision.ErrorResult!;
    }

    if (string.IsNullOrWhiteSpace(request.SystemRole))
    {
        return Results.BadRequest(new { error = "SystemRole є обов'язковим." });
    }

    var normalizedRole = SystemRoles.Normalize(request.SystemRole);
    if (string.IsNullOrEmpty(normalizedRole))
    {
        return Results.BadRequest(new { error = "Некоректна роль. Дозволено: worker, supervisor, admin, director." });
    }

    if (request.RoleTitle is not null && request.RoleTitle.Trim().Length > 256)
    {
        return Results.BadRequest(new { error = "Назва посади занадто довга (макс. 256 символів)." });
    }

    var updated = await repository.UpdateEmployeeRoleAsync(id, normalizedRole, request.IsActive, request.RoleTitle, cancellationToken);
    return updated is null
        ? Results.NotFound(new { error = $"Робітника з ID {id} не знайдено." })
        : Results.Ok(updated);
});

app.MapPost("/api/employees", async (
    HttpContext httpContext,
    RoleAuthHelper roleAuth,
    PinAuthRateLimiter rateLimiter,
    CreateEmployeeRequest request,
    IKpiRepository repository,
    CancellationToken cancellationToken) =>
{
    var decision = roleAuth.Authorize(httpContext, SystemRoles.Admin, rateLimiter);
    if (!decision.Allowed)
    {
        return decision.ErrorResult!;
    }

    if (string.IsNullOrWhiteSpace(request.BadgeCode) || string.IsNullOrWhiteSpace(request.FullName))
    {
        return Results.BadRequest(new { error = "BadgeCode та FullName є обов'язковими." });
    }

    if (request.BadgeCode.Trim().Length > 64 || request.FullName.Trim().Length > 256)
    {
        return Results.BadRequest(new { error = "Перевищено максимальну довжину бейджа (64) або ПІБ (256)." });
    }

    var normalizedRole = SystemRoles.Normalize(request.SystemRole);
    if (string.IsNullOrEmpty(normalizedRole))
    {
        return Results.BadRequest(new { error = "Некоректна роль. Дозволено: worker, supervisor, admin, director." });
    }

    try
    {
        var employee = await repository.AddEmployeeAsync(
            request.BadgeCode,
            request.FullName,
            request.DefaultShiftId,
            string.IsNullOrWhiteSpace(request.RoleTitle) ? "Оператор" : request.RoleTitle,
            normalizedRole,
            cancellationToken);

        return Results.Created($"/api/employees/{employee.Id}", employee);
    }
    catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
    {
        return Results.Conflict(new { error = $"Працівник із бейджем {request.BadgeCode} вже існує." });
    }
});

app.MapGet("/api/workstation-types", async (IKpiRepository repository, CancellationToken cancellationToken) =>
    Results.Ok(await repository.GetWorkstationTypesAsync(cancellationToken)));

app.MapPost("/api/workstation-types", async (
    HttpContext httpContext,
    RoleAuthHelper roleAuth,
    PinAuthRateLimiter rateLimiter,
    CreateWorkstationTypeRequest request,
    IKpiRepository repository,
    CancellationToken cancellationToken) =>
{
    var decision = roleAuth.Authorize(httpContext, SystemRoles.Admin, rateLimiter);
    if (!decision.Allowed)
    {
        return decision.ErrorResult!;
    }

    if (string.IsNullOrWhiteSpace(request.Code) || string.IsNullOrWhiteSpace(request.Name))
    {
        return Results.BadRequest(new { error = "Code та Name є обов'язковими." });
    }

    if (request.Code.Trim().Length > 64 || request.Name.Trim().Length > 256)
    {
        return Results.BadRequest(new { error = "Перевищено максимальну довжину коду (64) або назви (256)." });
    }

    try
    {
        var workstationType = await repository.AddWorkstationTypeAsync(
            request.Code,
            request.Name,
            cancellationToken);

        return Results.Created($"/api/workstation-types/{workstationType.Id}", workstationType);
    }
    catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
    {
        return Results.Conflict(new { error = $"Тип робочого місця {request.Code} вже існує." });
    }
});

app.MapGet("/api/operations", async (IKpiRepository repository, CancellationToken cancellationToken) =>
    Results.Ok(await repository.GetOperationsAsync(cancellationToken)));

app.MapPost("/api/operations", async (
    HttpContext httpContext,
    RoleAuthHelper roleAuth,
    PinAuthRateLimiter rateLimiter,
    CreateOperationRequest request,
    IKpiRepository repository,
    CancellationToken cancellationToken) =>
{
    var decision = roleAuth.Authorize(httpContext, SystemRoles.Admin, rateLimiter);
    if (!decision.Allowed)
    {
        return decision.ErrorResult!;
    }

    if (string.IsNullOrWhiteSpace(request.Code) ||
        string.IsNullOrWhiteSpace(request.Name) ||
        request.NormPerHour <= 0m ||
        request.KpiWeight <= 0m)
    {
        return Results.BadRequest(new { error = "Code, Name, NormPerHour > 0 та KpiWeight > 0 є обов'язковими." });
    }

    if (request.Code.Trim().Length > 64 || request.Name.Trim().Length > 256)
    {
        return Results.BadRequest(new { error = "Перевищено максимальну довжину коду (64) або назви (256)." });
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
            request.SequenceOrder,
            request.WorkstationTypeId,
            cancellationToken);

        return Results.Created($"/api/operations/{operation.Id}", operation);
    }
    catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
    {
        return Results.Conflict(new { error = $"Операція {request.Code} або вказаний порядок вже існує." });
    }
    catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.ForeignKeyViolation)
    {
        return Results.BadRequest(new { error = "Вказаний тип робочого місця не знайдено." });
    }
});

app.MapGet("/api/pallets", async (IKpiRepository repository, CancellationToken cancellationToken) =>
    Results.Ok(await repository.GetPalletsAsync(cancellationToken)));

app.MapPost("/api/pallets", async (
    HttpContext httpContext,
    RoleAuthHelper roleAuth,
    PinAuthRateLimiter rateLimiter,
    CreatePalletRequest request,
    IKpiRepository repository,
    CancellationToken cancellationToken) =>
{
    var decision = roleAuth.Authorize(httpContext, SystemRoles.Supervisor, rateLimiter);
    if (!decision.Allowed)
    {
        return decision.ErrorResult!;
    }

    if (string.IsNullOrWhiteSpace(request.QrCode) || request.ProductId <= 0 || request.PlannedQty <= 0m)
    {
        return Results.BadRequest(new { error = "QrCode, ProductId > 0 та PlannedQty > 0 є обов'язковими." });
    }

    if (request.QrCode.Trim().Length > 128)
    {
        return Results.BadRequest(new { error = "QR-код палети занадто довгий (макс. 128 символів)." });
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

app.MapGet("/api/products/routes", async (
    int? productId,
    IKpiRepository repository,
    CancellationToken cancellationToken) =>
    Results.Ok(await repository.GetProductRoutesAsync(productId, cancellationToken)));

app.MapPost("/api/products", async (
    HttpContext httpContext,
    RoleAuthHelper roleAuth,
    PinAuthRateLimiter rateLimiter,
    CreateProductRequest request,
    IKpiRepository repository,
    CancellationToken cancellationToken) =>
{
    var decision = roleAuth.Authorize(httpContext, SystemRoles.Admin, rateLimiter);
    if (!decision.Allowed)
    {
        return decision.ErrorResult!;
    }

    if (string.IsNullOrWhiteSpace(request.Sku) ||
        string.IsNullOrWhiteSpace(request.Name) ||
        request.UnitCost < 0m ||
        request.SalePrice < 0m)
    {
        return Results.BadRequest(new { error = "Sku, Name, UnitCost >= 0 та SalePrice >= 0 є обов'язковими." });
    }

    if (request.Sku.Trim().Length > 64 || request.Name.Trim().Length > 256)
    {
        return Results.BadRequest(new { error = "Перевищено максимальну довжину SKU (64) або назви (256)." });
    }

    var routeSteps = (request.RouteSteps ?? [])
        .Select(step => (step.OperationId, step.StepOrder))
        .ToList();

    if (routeSteps.Count > 0)
    {
        var operations = await repository.GetOperationsAsync(cancellationToken);
        var operationsById = operations.ToDictionary(operation => operation.Id);
        var validation = ProductRouteValidator.Validate(routeSteps, operationsById);
        if (!validation.IsValid)
        {
            return Results.BadRequest(new { error = validation.ErrorMessage });
        }
    }

    try
    {
        var created = await repository.AddProductWithRouteAsync(
            request.Sku,
            request.Name,
            request.UnitCost,
            request.SalePrice,
            routeSteps,
            cancellationToken);

        var createdSteps = await repository.GetProductRoutesAsync(created.Id, cancellationToken);
        return Results.Created($"/api/products/{created.Id}", new ProductWithRouteResponse(created, createdSteps));
    }
    catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
    {
        return Results.Conflict(new { error = $"Виріб із SKU {request.Sku} вже існує." });
    }
    catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.ForeignKeyViolation)
    {
        return Results.BadRequest(new { error = "Одну з операцій маршруту не знайдено." });
    }
});

app.MapPut("/api/products/{id:int}/route", async (
    HttpContext httpContext,
    RoleAuthHelper roleAuth,
    PinAuthRateLimiter rateLimiter,
    int id,
    UpdateProductRouteRequest request,
    IKpiRepository repository,
    CancellationToken cancellationToken) =>
{
    var decision = roleAuth.Authorize(httpContext, SystemRoles.Admin, rateLimiter);
    if (!decision.Allowed)
    {
        return decision.ErrorResult!;
    }

    var routeSteps = (request.RouteSteps ?? [])
        .Select(step => (step.OperationId, step.StepOrder))
        .ToList();

    var operations = await repository.GetOperationsAsync(cancellationToken);
    var operationsById = operations.ToDictionary(operation => operation.Id);
    var validation = ProductRouteValidator.Validate(routeSteps, operationsById);
    if (!validation.IsValid)
    {
        return Results.BadRequest(new { error = validation.ErrorMessage });
    }

    var updatedSteps = await repository.SetProductRouteAsync(id, routeSteps, cancellationToken);
    return updatedSteps is null
        ? Results.NotFound(new { error = $"Виріб #{id} не знайдено." })
        : Results.Ok(updatedSteps);
});

app.MapPatch("/api/products/{sku}/price", async (
    HttpContext httpContext,
    RoleAuthHelper roleAuth,
    PinAuthRateLimiter rateLimiter,
    string sku,
    UpdateProductPriceRequest request,
    IKpiRepository repository,
    CancellationToken cancellationToken) =>
{
    var decision = roleAuth.Authorize(httpContext, SystemRoles.Admin, rateLimiter);
    if (!decision.Allowed)
    {
        return decision.ErrorResult!;
    }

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
    HttpContext httpContext,
    RoleAuthHelper roleAuth,
    PinAuthRateLimiter rateLimiter,
    KpiEngineService engineService,
    IPaceLimiter paceLimiter,
    IHubContext<KpiBoardHub> hubContext,
    CancellationToken cancellationToken) =>
{
    var decision = roleAuth.Authorize(httpContext, SystemRoles.Supervisor, rateLimiter);
    if (!decision.Allowed)
    {
        return decision.ErrorResult!;
    }

    var nextShift = await engineService.SwitchToNextShiftAsync(cancellationToken);
    paceLimiter.Reset();
    await hubContext.Clients.All.SendAsync("ShiftSwitched", nextShift, cancellationToken);
    return Results.Ok(nextShift);
});

app.MapGet("/api/sales/summary", async (
    int? shiftId,
    IKpiRepository repository,
    CancellationToken cancellationToken) =>
    Results.Ok(await repository.GetSalesSummaryAsync(shiftId, cancellationToken)));

app.MapGet("/api/printers/tspl/status", (BluetoothTsplPrinterService printerService) =>
    Results.Ok(new TsplPrinterStatusResponse(printerService.IsSupported, defaultPrinterMac)));

app.MapPost("/api/printers/tspl/print", async (
    HttpContext httpContext,
    RoleAuthHelper roleAuth,
    PinAuthRateLimiter rateLimiter,
    PrintTsplRequest request,
    BluetoothTsplPrinterService printerService,
    CancellationToken cancellationToken) =>
{
    var decision = roleAuth.Authorize(httpContext, SystemRoles.Supervisor, rateLimiter);
    if (!decision.Allowed)
    {
        return decision.ErrorResult!;
    }

    var targetMac = string.IsNullOrWhiteSpace(request.BluetoothMac)
        ? defaultPrinterMac
        : request.BluetoothMac;

    if (!BluetoothMacParser.TryParse(targetMac, out var parsedMac))
    {
        return Results.BadRequest(new { error = "Вкажіть коректну MAC-адресу Bluetooth-принтера." });
    }

    if (string.IsNullOrWhiteSpace(request.TsplContent))
    {
        return Results.BadRequest(new { error = "TsplContent є обов'язковим." });
    }

    if (request.TsplContent.Length > BluetoothTsplPrinterService.MaxTsplLength)
    {
        return Results.BadRequest(new { error = $"Перевищено максимальний розмір TSPL ({BluetoothTsplPrinterService.MaxTsplLength} символів)." });
    }

    var result = await printerService.PrintAsync(targetMac, request.TsplContent, cancellationToken);
    if (!result.Success)
    {
        return Results.Json(
            new { error = result.ErrorMessage ?? "Помилка друку TSPL." },
            statusCode: StatusCodes.Status502BadGateway);
    }

    return Results.Ok(new
    {
        bytesSent = result.BytesSent,
        bluetoothMac = BluetoothMacParser.FormatNormalized(parsedMac)
    });
});

app.MapFallbackToFile("index.html");

app.Run();

static bool IsValidWorkerCredential(string? rawCode, bool requireQrToken)
{
    if (string.IsNullOrWhiteSpace(rawCode))
    {
        return false;
    }

    return !requireQrToken || WorkerQrTokenGenerator.IsWorkerQrToken(rawCode);
}

static IResult ForbiddenWorkerCredentialResult()
{
    return Results.Json(
        new { error = "Для цієї дії потрібен персональний QR-бейдж (KPIW:...).", errorCode = "INVALID_CREDENTIAL" },
        statusCode: StatusCodes.Status403Forbidden);
}

static PublicEmployeeDto ToPublicEmployee(Employee employee)
{
    return new PublicEmployeeDto(
        employee.Id,
        employee.FullName,
        employee.BadgeCode,
        employee.DefaultShiftId,
        employee.RoleTitle,
        employee.IsActive,
        employee.SystemRole);
}

static async Task<ShiftExecutionContext> LoadShiftContextAsync(
    IKpiRepository repository,
    IShiftBoardCache cache,
    KpiMultiplierPolicy multiplierPolicy,
    CancellationToken cancellationToken)
{
    var activeShiftTask = repository.GetActiveShiftAsync(cancellationToken);
    var employeesTask = repository.GetEmployeesAsync(cancellationToken);
    var operationsTask = repository.GetOperationsAsync(cancellationToken);
    await Task.WhenAll(activeShiftTask, employeesTask, operationsTask);

    var activeShift = activeShiftTask.Result;
    var employees = employeesTask.Result;
    var operations = operationsTask.Result;
    var auxiliaryLogsTask = repository.GetShiftAuxiliaryLogsAsync(activeShift.Id, cancellationToken: cancellationToken);
    var attendanceTask = repository.GetShiftAttendanceAsync(activeShift.Id, cancellationToken);
    var downtimeLogsTask = repository.GetShiftDowntimeLogsAsync(activeShift.Id, cancellationToken);
    await Task.WhenAll(auxiliaryLogsTask, attendanceTask, downtimeLogsTask);

    var nowUtc = DateTimeOffset.UtcNow;
    var operationById = operations.ToDictionary(operation => operation.Id);
    var snapshot = cache.GetBoardSnapshot();
    var hoursWorked = EarnedHoursCalculator.CalculateElapsedShiftHours(
        activeShift.StartedAt,
        nowUtc,
        multiplierPolicy.StandardShiftHours);

    return new ShiftExecutionContext(
        activeShift,
        employees,
        operationById,
        auxiliaryLogsTask.Result,
        attendanceTask.Result,
        downtimeLogsTask.Result,
        snapshot,
        hoursWorked,
        nowUtc);
}

static decimal CalculateOverlappingDowntimeHours(
    DateTimeOffset windowStartUtc,
    DateTimeOffset windowEndUtc,
    IReadOnlyList<ShopDowntimeLog> downtimeLogs,
    decimal maxHours)
{
    if (downtimeLogs.Count == 0 || windowEndUtc <= windowStartUtc || maxHours <= 0m)
    {
        return 0m;
    }

    var intervals = new List<(DateTimeOffset Start, DateTimeOffset End)>();
    foreach (var log in downtimeLogs)
    {
        var start = log.StartedAt > windowStartUtc ? log.StartedAt : windowStartUtc;
        var logEnd = log.EndedAt ?? windowEndUtc;
        var end = logEnd < windowEndUtc ? logEnd : windowEndUtc;
        if (end > start)
        {
            intervals.Add((start, end));
        }
    }

    if (intervals.Count == 0)
    {
        return 0m;
    }

    intervals.Sort((left, right) => left.Start.CompareTo(right.Start));
    var currentStart = intervals[0].Start;
    var currentEnd = intervals[0].End;
    double totalSeconds = 0d;

    for (var i = 1; i < intervals.Count; i++)
    {
        if (intervals[i].Start <= currentEnd)
        {
            if (intervals[i].End > currentEnd)
            {
                currentEnd = intervals[i].End;
            }
        }
        else
        {
            totalSeconds += (currentEnd - currentStart).TotalSeconds;
            currentStart = intervals[i].Start;
            currentEnd = intervals[i].End;
        }
    }

    totalSeconds += (currentEnd - currentStart).TotalSeconds;
    var hours = (decimal)(totalSeconds / 3600d);
    return Math.Round(Math.Min(maxHours, Math.Max(0m, hours)), 4);
}

static IReadOnlyList<EmployeePayrollRowDto> BuildEmployeePayrollRows(
    Shift activeShift,
    IReadOnlyList<Employee> employees,
    IReadOnlyDictionary<int, Operation> operationById,
    IReadOnlyDictionary<int, IReadOnlyDictionary<int, OperationStats>> snapshot,
    IReadOnlyList<AuxiliaryWorkLog> auxiliaryLogs,
    IReadOnlyList<EmployeeShiftAttendance> attendanceLogs,
    IReadOnlyList<ShopDowntimeLog> downtimeLogs,
    DateTimeOffset nowUtc,
    KpiMultiplierPolicy multiplierPolicy,
    IKpiPayPolicy payPolicy,
    IShiftTimePolicy shiftTimePolicy,
    decimal? baseHourlyRate)
{
    var logsByEmployee = auxiliaryLogs
        .GroupBy(log => log.EmployeeId)
        .ToDictionary(group => group.Key, group => (IReadOnlyList<AuxiliaryWorkLog>)group.ToList());

    var attendanceByEmployee = attendanceLogs
        .GroupBy(item => item.EmployeeId)
        .ToDictionary(group => group.Key, group => group.First());

    var activeEmployeeIds = snapshot.Keys
        .Union(logsByEmployee.Keys)
        .Union(attendanceByEmployee.Keys)
        .ToHashSet();

    var results = new List<EmployeePayrollRowDto>();
    foreach (var employee in employees.Where(item => activeEmployeeIds.Contains(item.Id)))
    {
        var entries = new List<OperationWorkEntry>();
        if (snapshot.TryGetValue(employee.Id, out var opStatsMap))
        {
            foreach (var pair in opStatsMap)
            {
                if (operationById.TryGetValue(pair.Key, out var operation))
                {
                    entries.Add(new OperationWorkEntry(operation, pair.Value));
                }
            }
        }

        var employeeLogs = logsByEmployee.TryGetValue(employee.Id, out var foundLogs)
            ? foundLogs
            : [];

        attendanceByEmployee.TryGetValue(employee.Id, out var attendance);
        var employeeShiftHours = shiftTimePolicy.CalculateShiftHours(
            activeShift,
            nowUtc,
            multiplierPolicy.StandardShiftHours,
            attendance?.CheckedInAt,
            attendance?.CheckedOutAt);

        var windowStart = attendance?.CheckedInAt ?? activeShift.StartedAt;
        var windowEnd = attendance?.CheckedOutAt ?? nowUtc;
        var systemicDowntimeHours = CalculateOverlappingDowntimeHours(
            windowStart,
            windowEnd,
            downtimeLogs,
            employeeShiftHours);

        var summary = EarnedHoursCalculator.CalculateShiftSummary(
            employee.Id,
            employeeShiftHours,
            entries,
            employeeLogs,
            multiplierPolicy,
            payPolicy,
            systemicDowntimeHours);

        decimal? estimatedPay = baseHourlyRate.HasValue
            ? EarnedHoursCalculator.CalculateShiftPay(summary, baseHourlyRate.Value, payPolicy)
            : null;

        results.Add(new EmployeePayrollRowDto(
            employee.Id,
            employee.BadgeCode,
            employee.FullName,
            summary,
            estimatedPay));
    }

    return results
        .OrderBy(row => row.BadgeCode, StringComparer.OrdinalIgnoreCase)
        .ToList();
}

internal sealed record ShiftExecutionContext(
    Shift ActiveShift,
    IReadOnlyList<Employee> Employees,
    IReadOnlyDictionary<int, Operation> OperationById,
    IReadOnlyList<AuxiliaryWorkLog> AuxiliaryLogs,
    IReadOnlyList<EmployeeShiftAttendance> Attendance,
    IReadOnlyList<ShopDowntimeLog> DowntimeLogs,
    IReadOnlyDictionary<int, IReadOnlyDictionary<int, OperationStats>> Snapshot,
    decimal HoursWorked,
    DateTimeOffset NowUtc);

public partial class Program
{
}
