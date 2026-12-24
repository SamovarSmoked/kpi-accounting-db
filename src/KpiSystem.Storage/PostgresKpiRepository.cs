using System.Data;
using Dapper;
using KpiSystem.Domain;
using KpiSystem.Domain.Policies;
using Npgsql;

namespace KpiSystem.Storage;

public sealed record AtomicScanResult(
    bool Success,
    string? ErrorCode,
    string? ErrorMessage,
    long ScanEventId,
    decimal GoodQty,
    decimal DefectQty,
    SaleEntry? Sale);

public sealed record AuxiliaryOperationResult(
    AuxiliaryWorkLog? Log,
    string? ErrorCode,
    string? ErrorMessage);

public sealed record ReverseScanResult(
    bool Success,
    string? ErrorCode,
    string? ErrorMessage,
    long? ReversalEventId,
    long? ReversedEventId,
    int? ShiftId);

public sealed record ReworkResolutionResult(
    bool Success,
    string? ErrorCode,
    string? ErrorMessage,
    ReworkQueueItem? Item,
    long? ReturnScanEventId);

public interface IKpiRepository
{
    Task<Shift> GetActiveShiftAsync(CancellationToken cancellationToken = default);
    Task<Shift> SwitchToNextShiftAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Employee>> GetEmployeesAsync(CancellationToken cancellationToken = default);
    Task<Employee?> GetEmployeeByBadgeAsync(string badgeCode, CancellationToken cancellationToken = default);
    Task<Employee> AddEmployeeAsync(string badgeCode, string fullName, int? defaultShiftId, string roleTitle = "Оператор", string systemRole = SystemRoles.Worker, CancellationToken cancellationToken = default);
    Task<Employee?> UpdateEmployeeRoleAsync(int employeeId, string systemRole, bool? isActive = null, string? roleTitle = null, CancellationToken cancellationToken = default);
    Task<Employee?> RegenerateEmployeeQrTokenAsync(int employeeId, string newQrToken, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<WorkstationType>> GetWorkstationTypesAsync(CancellationToken cancellationToken = default);
    Task<WorkstationType> AddWorkstationTypeAsync(string code, string name, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Operation>> GetOperationsAsync(CancellationToken cancellationToken = default);
    Task<Operation?> GetOperationByCodeAsync(string code, CancellationToken cancellationToken = default);
    Task<Operation> AddOperationAsync(string code, string name, decimal normPerHour, decimal kpiWeight, bool isPacking = false, bool isFinalSale = false, int? sequenceOrder = null, int? workstationTypeId = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Pallet>> GetPalletsAsync(CancellationToken cancellationToken = default);
    Task<PalletStatusSummary> GetPalletStatusSummaryAsync(CancellationToken cancellationToken = default);
    Task<Pallet?> GetPalletByQrAsync(string qrCode, CancellationToken cancellationToken = default);
    Task<Pallet> AddPalletAsync(string qrCode, int productId, decimal plannedQty, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Product>> GetProductsAsync(CancellationToken cancellationToken = default);
    Task<Product> AddProductWithRouteAsync(string sku, string name, decimal unitCost, decimal salePrice, IReadOnlyList<(int OperationId, int StepOrder)>? routeSteps = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ProductRouteStep>> GetProductRoutesAsync(int? productId = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ProductRouteStep>?> SetProductRouteAsync(int productId, IReadOnlyList<(int OperationId, int StepOrder)> routeSteps, CancellationToken cancellationToken = default);
    Task<Product?> UpdateProductPriceAsync(string sku, decimal newSalePrice, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ShiftBoardRow>> GetShiftAggregatesAsync(int shiftId, CancellationToken cancellationToken = default);
    Task<long> InsertScanEventAsync(int shiftId, int employeeId, int operationId, int palletId, decimal goodQty, decimal defectQty, DateTimeOffset scannedAt, int operationVersion = 1, CancellationToken cancellationToken = default);
    Task<AtomicScanResult> RecordPalletScanAtomicAsync(int shiftId, Employee employee, Operation operation, string palletQrCode, decimal defectQty, decimal? overrideGoodQty, DateTimeOffset scannedAt, CancellationToken cancellationToken = default);
    Task<AtomicScanResult> RecordPalletScanAtomicAsync(int shiftId, Employee employee, Operation operation, string palletQrCode, decimal defectQty, decimal? overrideGoodQty, DateTimeOffset scannedAt, string? defectReasonCode, IPalletFlowPolicy? palletFlowPolicy, IDefectDispositionPolicy? defectDispositionPolicy, FactoryProfile? factoryProfile, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RecentScanEventDto>> GetRecentShiftScansAsync(int shiftId, int limit = 50, CancellationToken cancellationToken = default);
    Task<ReverseScanResult> ReverseScanEventAtomicAsync(long scanEventId, string reversedBy, string reasonCode, DateTimeOffset reversedAt, CancellationToken cancellationToken = default);
    Task<EmployeeShiftAttendance> CheckInEmployeeAsync(int shiftId, int employeeId, DateTimeOffset checkedInAt, CancellationToken cancellationToken = default);
    Task<EmployeeShiftAttendance?> CheckOutEmployeeAsync(int shiftId, int employeeId, DateTimeOffset checkedOutAt, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<EmployeeShiftAttendance>> GetShiftAttendanceAsync(int shiftId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ShopDowntimeLog>> GetActiveDowntimeAsync(int shiftId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ShopDowntimeLog>> GetShiftDowntimeLogsAsync(int shiftId, CancellationToken cancellationToken = default);
    Task<ShopDowntimeLog> StartDowntimeAsync(int shiftId, int? workstationTypeId, string reasonCode, string reasonText, string startedBy, DateTimeOffset startedAt, CancellationToken cancellationToken = default);
    Task<ShopDowntimeLog?> StopDowntimeAsync(long downtimeId, string endedBy, DateTimeOffset endedAt, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ReworkQueueItem>> GetReworkQueueAsync(string? status = "pending", CancellationToken cancellationToken = default);
    Task<ReworkResolutionResult> ResolveReworkItemAtomicAsync(long reworkId, bool repaired, string resolvedBy, DateTimeOffset resolvedAt, CancellationToken cancellationToken = default);
    Task<SaleEntry?> GetSaleByScanEventIdAsync(long scanEventId, CancellationToken cancellationToken = default);
    Task<SalesSummary> GetSalesSummaryAsync(int? shiftId = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<HourlyScanBucket>> GetShiftHourlyStatsAsync(int shiftId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AuxiliaryTask>> GetAuxiliaryTasksAsync(CancellationToken cancellationToken = default);
    Task<AuxiliaryTask?> GetAuxiliaryTaskByCodeAsync(string code, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AuxiliaryWorkLog>> GetShiftAuxiliaryLogsAsync(int shiftId, int? employeeId = null, CancellationToken cancellationToken = default);
    Task<AuxiliaryWorkLog?> GetAuxiliaryLogByIdAsync(long logId, CancellationToken cancellationToken = default);
    Task<AuxiliaryWorkLog?> GetActiveAuxiliarySessionAsync(int shiftId, int employeeId, CancellationToken cancellationToken = default);
    Task<AuxiliaryWorkLog> StartAuxiliarySessionAsync(int shiftId, int employeeId, int taskId, DateTimeOffset startedAt, CancellationToken cancellationToken = default);
    Task<AuxiliaryWorkLog?> CompleteAuxiliarySessionAsync(long logId, DateTimeOffset endedAt, decimal durationMinutes, string status, CancellationToken cancellationToken = default);
    Task<AuxiliaryOperationResult> CompleteAuxiliarySessionAtomicAsync(int shiftId, int employeeId, DateTimeOffset endedAt, decimal standardShiftHours, IAuxiliaryTimeBoxPolicy timeBoxPolicy, CancellationToken cancellationToken = default);
    Task<AuxiliaryWorkLog> RecordMicroTaskLogAsync(int shiftId, int employeeId, int taskId, DateTimeOffset occurredAt, decimal durationMinutes, string status, CancellationToken cancellationToken = default);
    Task<AuxiliaryOperationResult> RecordMicroTaskAtomicAsync(int shiftId, int employeeId, AuxiliaryTask task, DateTimeOffset occurredAt, decimal standardShiftHours, IAuxiliaryTimeBoxPolicy timeBoxPolicy, CancellationToken cancellationToken = default);
    Task<AuxiliaryWorkLog?> UpdateAuxiliaryLogStatusAsync(long logId, string status, string approvedBy, CancellationToken cancellationToken = default);
}

public sealed class PostgresKpiRepository : IKpiRepository
{
    private readonly string _connectionString;

    static PostgresKpiRepository()
    {
        SqlMapper.AddTypeHandler(new UtcDateTimeOffsetHandler());
    }

    public PostgresKpiRepository(string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        _connectionString = connectionString;
    }

    public async Task<Shift> GetActiveShiftAsync(CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                id AS Id,
                shift_order AS ShiftOrder,
                name AS Name,
                started_at AS StartedAt,
                ended_at AS EndedAt,
                is_active AS IsActive
            FROM shifts
            WHERE is_active = TRUE
            ORDER BY shift_order
            LIMIT 1;
            """;

        await using var connection = await OpenConnectionAsync(cancellationToken);
        var shift = await connection.QuerySingleOrDefaultAsync<Shift>(new CommandDefinition(sql, cancellationToken: cancellationToken));
        return shift ?? throw new InvalidOperationException("No active shift found in database.");
    }

    public async Task<Shift> SwitchToNextShiftAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        const string currentSql = """
            SELECT
                id AS Id,
                shift_order AS ShiftOrder,
                name AS Name,
                started_at AS StartedAt,
                ended_at AS EndedAt,
                is_active AS IsActive
            FROM shifts
            WHERE is_active = TRUE
            ORDER BY shift_order
            LIMIT 1
            FOR UPDATE;
            """;

        var currentShift = await connection.QuerySingleOrDefaultAsync<Shift>(
            new CommandDefinition(currentSql, transaction: transaction, cancellationToken: cancellationToken))
            ?? throw new InvalidOperationException("No active shift found to close.");

        const string closeSql = """
            UPDATE shifts
            SET is_active = FALSE,
                ended_at = NOW()
            WHERE id = @Id;
            """;

        await connection.ExecuteAsync(
            new CommandDefinition(closeSql, new { currentShift.Id }, transaction: transaction, cancellationToken: cancellationToken));

        const string closeAuxSessionsSql = """
            UPDATE auxiliary_work_logs
            SET ended_at = NOW(),
                duration_minutes = GREATEST(0.01, ROUND((EXTRACT(EPOCH FROM (NOW() - started_at)) / 60.0)::numeric, 2)),
                status = 'pending_approval'
            WHERE shift_id = @Id
              AND status = 'in_progress';
            """;

        await connection.ExecuteAsync(
            new CommandDefinition(closeAuxSessionsSql, new { currentShift.Id }, transaction: transaction, cancellationToken: cancellationToken));

        const string nextExistingSql = """
            SELECT
                id AS Id,
                shift_order AS ShiftOrder,
                name AS Name,
                started_at AS StartedAt,
                ended_at AS EndedAt,
                is_active AS IsActive
            FROM shifts
            WHERE shift_order > @CurrentOrder
            ORDER BY shift_order
            LIMIT 1
            FOR UPDATE;
            """;

        var nextExistingShift = await connection.QuerySingleOrDefaultAsync<Shift>(
            new CommandDefinition(nextExistingSql, new { CurrentOrder = currentShift.ShiftOrder }, transaction: transaction, cancellationToken: cancellationToken));

        Shift activatedShift;
        if (nextExistingShift is not null)
        {
            const string activateSql = """
                UPDATE shifts
                SET is_active = TRUE,
                    started_at = NOW(),
                    ended_at = NULL
                WHERE id = @Id
                RETURNING
                    id AS Id,
                    shift_order AS ShiftOrder,
                    name AS Name,
                    started_at AS StartedAt,
                    ended_at AS EndedAt,
                    is_active AS IsActive;
                """;

            activatedShift = await connection.QuerySingleAsync<Shift>(
                new CommandDefinition(activateSql, new { nextExistingShift.Id }, transaction: transaction, cancellationToken: cancellationToken));
        }
        else
        {
            var nextOrder = currentShift.ShiftOrder + 1;
            const string insertShiftSql = """
                INSERT INTO shifts (shift_order, name, started_at, ended_at, is_active)
                VALUES (@ShiftOrder, @Name, NOW(), NULL, TRUE)
                RETURNING
                    id AS Id,
                    shift_order AS ShiftOrder,
                    name AS Name,
                    started_at AS StartedAt,
                    ended_at AS EndedAt,
                    is_active AS IsActive;
                """;

            activatedShift = await connection.QuerySingleAsync<Shift>(
                new CommandDefinition(insertShiftSql, new { ShiftOrder = nextOrder, Name = $"Зміна {nextOrder}" }, transaction: transaction, cancellationToken: cancellationToken));
        }

        await transaction.CommitAsync(cancellationToken);
        return activatedShift;
    }

    public async Task<IReadOnlyList<Employee>> GetEmployeesAsync(CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                id AS Id,
                full_name AS FullName,
                badge_code AS BadgeCode,
                default_shift_id AS DefaultShiftId,
                role_title AS RoleTitle,
                is_active AS IsActive,
                qr_token AS QrToken,
                system_role AS SystemRole
            FROM employees
            ORDER BY id;
            """;

        await using var connection = await OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<Employee>(new CommandDefinition(sql, cancellationToken: cancellationToken));
        return rows.AsList();
    }

    public async Task<Employee?> GetEmployeeByBadgeAsync(string badgeCode, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                id AS Id,
                full_name AS FullName,
                badge_code AS BadgeCode,
                default_shift_id AS DefaultShiftId,
                role_title AS RoleTitle,
                is_active AS IsActive,
                qr_token AS QrToken,
                system_role AS SystemRole
            FROM employees
            WHERE UPPER(badge_code) = UPPER(@BadgeCode)
               OR UPPER(qr_token) = UPPER(@BadgeCode)
            LIMIT 1;
            """;

        await using var connection = await OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<Employee>(
            new CommandDefinition(sql, new { BadgeCode = badgeCode.Trim() }, cancellationToken: cancellationToken));
    }

    public async Task<Employee> AddEmployeeAsync(
        string badgeCode,
        string fullName,
        int? defaultShiftId,
        string roleTitle = "Оператор",
        string systemRole = SystemRoles.Worker,
        CancellationToken cancellationToken = default)
    {
        var normalizedRole = SystemRoles.Normalize(systemRole);
        if (string.IsNullOrEmpty(normalizedRole))
        {
            throw new ArgumentException($"Unsupported system role: {systemRole}", nameof(systemRole));
        }

        var qrToken = WorkerQrTokenGenerator.Generate(badgeCode);
        const string sql = """
            INSERT INTO employees (full_name, badge_code, qr_token, default_shift_id, role_title, system_role)
            VALUES (@FullName, UPPER(@BadgeCode), @QrToken, @DefaultShiftId, @RoleTitle, @SystemRole)
            RETURNING
                id AS Id,
                full_name AS FullName,
                badge_code AS BadgeCode,
                default_shift_id AS DefaultShiftId,
                role_title AS RoleTitle,
                is_active AS IsActive,
                qr_token AS QrToken,
                system_role AS SystemRole;
            """;

        await using var connection = await OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleAsync<Employee>(new CommandDefinition(
            sql,
            new
            {
                FullName = fullName.Trim(),
                BadgeCode = badgeCode.Trim(),
                QrToken = qrToken,
                DefaultShiftId = defaultShiftId,
                RoleTitle = roleTitle.Trim(),
                SystemRole = normalizedRole
            },
            cancellationToken: cancellationToken));
    }

    public async Task<Employee?> UpdateEmployeeRoleAsync(
        int employeeId,
        string systemRole,
        bool? isActive = null,
        string? roleTitle = null,
        CancellationToken cancellationToken = default)
    {
        var normalizedRole = SystemRoles.Normalize(systemRole);
        if (string.IsNullOrEmpty(normalizedRole))
        {
            throw new ArgumentException($"Unsupported system role: {systemRole}", nameof(systemRole));
        }

        var trimmedTitle = string.IsNullOrWhiteSpace(roleTitle) ? null : roleTitle.Trim();
        const string sql = """
            UPDATE employees
            SET system_role = @SystemRole,
                is_active = COALESCE(@IsActive, is_active),
                role_title = COALESCE(@RoleTitle, role_title)
            WHERE id = @EmployeeId
            RETURNING
                id AS Id,
                full_name AS FullName,
                badge_code AS BadgeCode,
                default_shift_id AS DefaultShiftId,
                role_title AS RoleTitle,
                is_active AS IsActive,
                qr_token AS QrToken,
                system_role AS SystemRole;
            """;

        await using var connection = await OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<Employee>(new CommandDefinition(
            sql,
            new
            {
                EmployeeId = employeeId,
                SystemRole = normalizedRole,
                IsActive = isActive,
                RoleTitle = trimmedTitle
            },
            cancellationToken: cancellationToken));
    }

    public async Task<Employee?> RegenerateEmployeeQrTokenAsync(
        int employeeId,
        string newQrToken,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            UPDATE employees
            SET qr_token = @QrToken
            WHERE id = @EmployeeId
            RETURNING
                id AS Id,
                full_name AS FullName,
                badge_code AS BadgeCode,
                default_shift_id AS DefaultShiftId,
                role_title AS RoleTitle,
                is_active AS IsActive,
                qr_token AS QrToken,
                system_role AS SystemRole;
            """;

        await using var connection = await OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<Employee>(new CommandDefinition(
            sql,
            new
            {
                EmployeeId = employeeId,
                QrToken = newQrToken
            },
            cancellationToken: cancellationToken));
    }

    public async Task<IReadOnlyList<WorkstationType>> GetWorkstationTypesAsync(CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                id AS Id,
                code AS Code,
                name AS Name,
                is_active AS IsActive
            FROM workstation_types
            ORDER BY id;
            """;

        await using var connection = await OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<WorkstationType>(new CommandDefinition(sql, cancellationToken: cancellationToken));
        return rows.AsList();
    }

    public async Task<WorkstationType> AddWorkstationTypeAsync(
        string code,
        string name,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            INSERT INTO workstation_types (code, name)
            VALUES (UPPER(@Code), @Name)
            RETURNING
                id AS Id,
                code AS Code,
                name AS Name,
                is_active AS IsActive;
            """;

        await using var connection = await OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleAsync<WorkstationType>(new CommandDefinition(
            sql,
            new
            {
                Code = code.Trim(),
                Name = name.Trim()
            },
            cancellationToken: cancellationToken));
    }

    public async Task<IReadOnlyList<Operation>> GetOperationsAsync(CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                op.id AS Id,
                op.code AS Code,
                op.name AS Name,
                op.sequence_order AS SequenceOrder,
                op.norm_per_hour AS NormPerHour,
                op.kpi_weight AS KpiWeight,
                op.is_packing AS IsPacking,
                op.is_final_sale AS IsFinalSale,
                op.version AS Version,
                op.is_active AS IsActive,
                CASE
                    WHEN (op.rules_json->>'min_seconds_between_scans') ~ '^\d+$'
                    THEN (op.rules_json->>'min_seconds_between_scans')::int
                    ELSE NULL
                END AS MinSecondsBetweenScans,
                op.workstation_type_id AS WorkstationTypeId,
                wt.code AS WorkstationTypeCode,
                wt.name AS WorkstationTypeName
            FROM operations op
            LEFT JOIN workstation_types wt ON wt.id = op.workstation_type_id
            ORDER BY op.sequence_order, op.id;
            """;

        await using var connection = await OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<Operation>(new CommandDefinition(sql, cancellationToken: cancellationToken));
        return rows.AsList();
    }

    public async Task<Operation?> GetOperationByCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                op.id AS Id,
                op.code AS Code,
                op.name AS Name,
                op.sequence_order AS SequenceOrder,
                op.norm_per_hour AS NormPerHour,
                op.kpi_weight AS KpiWeight,
                op.is_packing AS IsPacking,
                op.is_final_sale AS IsFinalSale,
                op.version AS Version,
                op.is_active AS IsActive,
                CASE
                    WHEN (op.rules_json->>'min_seconds_between_scans') ~ '^\d+$'
                    THEN (op.rules_json->>'min_seconds_between_scans')::int
                    ELSE NULL
                END AS MinSecondsBetweenScans,
                op.workstation_type_id AS WorkstationTypeId,
                wt.code AS WorkstationTypeCode,
                wt.name AS WorkstationTypeName
            FROM operations op
            LEFT JOIN workstation_types wt ON wt.id = op.workstation_type_id
            WHERE UPPER(op.code) = UPPER(@Code)
            LIMIT 1;
            """;

        await using var connection = await OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<Operation>(
            new CommandDefinition(sql, new { Code = code.Trim() }, cancellationToken: cancellationToken));
    }

    public async Task<Operation> AddOperationAsync(
        string code,
        string name,
        decimal normPerHour,
        decimal kpiWeight,
        bool isPacking = false,
        bool isFinalSale = false,
        int? sequenceOrder = null,
        int? workstationTypeId = null,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            WITH inserted AS (
                INSERT INTO operations (code, name, sequence_order, norm_per_hour, kpi_weight, workstation_type_id, is_packing, is_final_sale)
                VALUES (
                    UPPER(@Code),
                    @Name,
                    COALESCE(@SequenceOrder, (SELECT COALESCE(MAX(sequence_order), 0) + 10 FROM operations)),
                    @NormPerHour,
                    @KpiWeight,
                    @WorkstationTypeId,
                    @IsPacking,
                    @IsFinalSale
                )
                RETURNING *
            )
            SELECT
                op.id AS Id,
                op.code AS Code,
                op.name AS Name,
                op.sequence_order AS SequenceOrder,
                op.norm_per_hour AS NormPerHour,
                op.kpi_weight AS KpiWeight,
                op.is_packing AS IsPacking,
                op.is_final_sale AS IsFinalSale,
                op.version AS Version,
                op.is_active AS IsActive,
                CASE
                    WHEN (op.rules_json->>'min_seconds_between_scans') ~ '^\d+$'
                    THEN (op.rules_json->>'min_seconds_between_scans')::int
                    ELSE NULL
                END AS MinSecondsBetweenScans,
                op.workstation_type_id AS WorkstationTypeId,
                wt.code AS WorkstationTypeCode,
                wt.name AS WorkstationTypeName
            FROM inserted op
            LEFT JOIN workstation_types wt ON wt.id = op.workstation_type_id;
            """;

        await using var connection = await OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleAsync<Operation>(new CommandDefinition(
            sql,
            new
            {
                Code = code.Trim(),
                Name = name.Trim(),
                SequenceOrder = sequenceOrder,
                NormPerHour = normPerHour,
                KpiWeight = kpiWeight,
                WorkstationTypeId = workstationTypeId,
                IsPacking = isPacking,
                IsFinalSale = isFinalSale
            },
            cancellationToken: cancellationToken));
    }

    public async Task<IReadOnlyList<Pallet>> GetPalletsAsync(CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                id AS Id,
                qr_code AS QrCode,
                product_id AS ProductId,
                planned_qty AS PlannedQty,
                status AS Status,
                last_completed_order AS LastCompletedOrder,
                available_qty AS AvailableQty
            FROM pallets
            ORDER BY id;
            """;

        await using var connection = await OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<Pallet>(new CommandDefinition(sql, cancellationToken: cancellationToken));
        return rows.AsList();
    }

    public async Task<PalletStatusSummary> GetPalletStatusSummaryAsync(CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                COUNT(*) FILTER (WHERE status = 'in_production')::int AS InProduction,
                COUNT(*) FILTER (WHERE status = 'packed')::int AS Packed,
                COUNT(*) FILTER (WHERE status = 'sold')::int AS Sold,
                COUNT(*) FILTER (WHERE status = 'scrapped')::int AS Scrapped
            FROM pallets;
            """;

        await using var connection = await OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleAsync<PalletStatusSummary>(new CommandDefinition(sql, cancellationToken: cancellationToken));
    }

    public async Task<Pallet?> GetPalletByQrAsync(string qrCode, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                id AS Id,
                qr_code AS QrCode,
                product_id AS ProductId,
                planned_qty AS PlannedQty,
                status AS Status,
                last_completed_order AS LastCompletedOrder,
                available_qty AS AvailableQty
            FROM pallets
            WHERE UPPER(qr_code) = UPPER(@QrCode)
            LIMIT 1;
            """;

        await using var connection = await OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<Pallet>(
            new CommandDefinition(sql, new { QrCode = qrCode.Trim() }, cancellationToken: cancellationToken));
    }

    public async Task<Pallet> AddPalletAsync(
        string qrCode,
        int productId,
        decimal plannedQty,
        CancellationToken cancellationToken = default)
    {
        if (plannedQty <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(plannedQty));
        }

        const string sql = """
            INSERT INTO pallets (qr_code, product_id, planned_qty, available_qty)
            VALUES (UPPER(@QrCode), @ProductId, @PlannedQty, @PlannedQty)
            RETURNING
                id AS Id,
                qr_code AS QrCode,
                product_id AS ProductId,
                planned_qty AS PlannedQty,
                status AS Status,
                last_completed_order AS LastCompletedOrder,
                available_qty AS AvailableQty;
            """;

        await using var connection = await OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleAsync<Pallet>(new CommandDefinition(
            sql,
            new
            {
                QrCode = qrCode.Trim(),
                ProductId = productId,
                PlannedQty = plannedQty
            },
            cancellationToken: cancellationToken));
    }

    public async Task<IReadOnlyList<Product>> GetProductsAsync(CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                id AS Id,
                sku AS Sku,
                name AS Name,
                unit_cost AS UnitCost,
                sale_price AS SalePrice
            FROM products
            ORDER BY id;
            """;

        await using var connection = await OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<Product>(new CommandDefinition(sql, cancellationToken: cancellationToken));
        return rows.AsList();
    }

    public async Task<Product> AddProductWithRouteAsync(
        string sku,
        string name,
        decimal unitCost,
        decimal salePrice,
        IReadOnlyList<(int OperationId, int StepOrder)>? routeSteps = null,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        const string insertProductSql = """
            INSERT INTO products (sku, name, unit_cost, sale_price)
            VALUES (UPPER(@Sku), @Name, @UnitCost, @SalePrice)
            RETURNING
                id AS Id,
                sku AS Sku,
                name AS Name,
                unit_cost AS UnitCost,
                sale_price AS SalePrice;
            """;

        var product = await connection.QuerySingleAsync<Product>(new CommandDefinition(
            insertProductSql,
            new
            {
                Sku = sku.Trim(),
                Name = name.Trim(),
                UnitCost = unitCost,
                SalePrice = salePrice
            },
            transaction: transaction,
            cancellationToken: cancellationToken));

        if (routeSteps is { Count: > 0 })
        {
            const string insertStepSql = """
                INSERT INTO product_routes (product_id, operation_id, step_order)
                VALUES (@ProductId, @OperationId, @StepOrder);
                """;

            foreach (var (operationId, stepOrder) in routeSteps.OrderBy(step => step.StepOrder))
            {
                await connection.ExecuteAsync(new CommandDefinition(
                    insertStepSql,
                    new
                    {
                        ProductId = product.Id,
                        OperationId = operationId,
                        StepOrder = stepOrder
                    },
                    transaction: transaction,
                    cancellationToken: cancellationToken));
            }
        }

        await transaction.CommitAsync(cancellationToken);
        return product;
    }

    public async Task<IReadOnlyList<ProductRouteStep>> GetProductRoutesAsync(
        int? productId = null,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                pr.id AS Id,
                pr.product_id AS ProductId,
                pr.operation_id AS OperationId,
                pr.step_order AS StepOrder,
                op.code AS OperationCode,
                op.name AS OperationName,
                op.workstation_type_id AS WorkstationTypeId,
                wt.code AS WorkstationTypeCode,
                wt.name AS WorkstationTypeName
            FROM product_routes pr
            JOIN operations op ON op.id = pr.operation_id
            LEFT JOIN workstation_types wt ON wt.id = op.workstation_type_id
            WHERE (@ProductId IS NULL OR pr.product_id = @ProductId)
            ORDER BY pr.product_id, pr.step_order, pr.id;
            """;

        await using var connection = await OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<ProductRouteStep>(
            new CommandDefinition(sql, new { ProductId = productId }, cancellationToken: cancellationToken));
        return rows.AsList();
    }

    public async Task<IReadOnlyList<ProductRouteStep>?> SetProductRouteAsync(
        int productId,
        IReadOnlyList<(int OperationId, int StepOrder)> routeSteps,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var existingId = await connection.ExecuteScalarAsync<int?>(new CommandDefinition(
            "SELECT id FROM products WHERE id = @ProductId FOR UPDATE;",
            new { ProductId = productId },
            transaction: transaction,
            cancellationToken: cancellationToken));

        if (!existingId.HasValue)
        {
            return null;
        }

        await connection.ExecuteAsync(new CommandDefinition(
            "DELETE FROM product_routes WHERE product_id = @ProductId;",
            new { ProductId = productId },
            transaction: transaction,
            cancellationToken: cancellationToken));

        const string insertStepSql = """
            INSERT INTO product_routes (product_id, operation_id, step_order)
            VALUES (@ProductId, @OperationId, @StepOrder);
            """;

        foreach (var (operationId, stepOrder) in routeSteps.OrderBy(step => step.StepOrder))
        {
            await connection.ExecuteAsync(new CommandDefinition(
                insertStepSql,
                new
                {
                    ProductId = productId,
                    OperationId = operationId,
                    StepOrder = stepOrder
                },
                transaction: transaction,
                cancellationToken: cancellationToken));
        }

        const string selectSql = """
            SELECT
                pr.id AS Id,
                pr.product_id AS ProductId,
                pr.operation_id AS OperationId,
                pr.step_order AS StepOrder,
                op.code AS OperationCode,
                op.name AS OperationName,
                op.workstation_type_id AS WorkstationTypeId,
                wt.code AS WorkstationTypeCode,
                wt.name AS WorkstationTypeName
            FROM product_routes pr
            JOIN operations op ON op.id = pr.operation_id
            LEFT JOIN workstation_types wt ON wt.id = op.workstation_type_id
            WHERE pr.product_id = @ProductId
            ORDER BY pr.step_order, pr.id;
            """;

        var steps = (await connection.QueryAsync<ProductRouteStep>(new CommandDefinition(
            selectSql,
            new { ProductId = productId },
            transaction: transaction,
            cancellationToken: cancellationToken))).AsList();

        await transaction.CommitAsync(cancellationToken);
        return steps;
    }

    public async Task<Product?> UpdateProductPriceAsync(string sku, decimal newSalePrice, CancellationToken cancellationToken = default)
    {
        if (newSalePrice < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(newSalePrice));
        }

        const string sql = """
            UPDATE products
            SET sale_price = @NewSalePrice
            WHERE UPPER(sku) = UPPER(@Sku)
            RETURNING
                id AS Id,
                sku AS Sku,
                name AS Name,
                unit_cost AS UnitCost,
                sale_price AS SalePrice;
            """;

        await using var connection = await OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<Product>(
            new CommandDefinition(sql, new { Sku = sku.Trim(), NewSalePrice = newSalePrice }, cancellationToken: cancellationToken));
    }

    public async Task<IReadOnlyList<ShiftBoardRow>> GetShiftAggregatesAsync(int shiftId, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                employee_id AS EmployeeId,
                operation_id AS OperationId,
                GREATEST(0, COALESCE(SUM(CASE
                    WHEN event_type IN ('scan', 'rescan', 'partial_scan') THEN good_qty
                    WHEN event_type = 'reversal' THEN -good_qty
                    ELSE 0
                END), 0))::numeric AS GoodQty,
                GREATEST(0, COALESCE(SUM(CASE
                    WHEN event_type IN ('scan', 'rescan', 'partial_scan') THEN defect_qty
                    WHEN event_type = 'reversal' THEN -defect_qty
                    ELSE 0
                END), 0))::numeric AS DefectQty,
                GREATEST(0, COALESCE(SUM(CASE
                    WHEN event_type IN ('scan', 'rescan', 'partial_scan') THEN 1
                    WHEN event_type = 'reversal' THEN -1
                    ELSE 0
                END), 0))::int AS PalletsCount,
                MAX(scanned_at) FILTER (WHERE event_type IN ('scan', 'rescan', 'partial_scan')) AS LastScanAt
            FROM scan_events
            WHERE shift_id = @ShiftId
              AND event_type IN ('scan', 'rescan', 'partial_scan', 'reversal')
            GROUP BY employee_id, operation_id
            HAVING COALESCE(SUM(CASE
                WHEN event_type IN ('scan', 'rescan', 'partial_scan') THEN 1
                WHEN event_type = 'reversal' THEN -1
                ELSE 0
            END), 0) > 0;
            """;

        await using var connection = await OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<ShiftBoardRow>(
            new CommandDefinition(sql, new { ShiftId = shiftId }, cancellationToken: cancellationToken));
        return rows.AsList();
    }

    public async Task<long> InsertScanEventAsync(
        int shiftId,
        int employeeId,
        int operationId,
        int palletId,
        decimal goodQty,
        decimal defectQty,
        DateTimeOffset scannedAt,
        int operationVersion = 1,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            INSERT INTO scan_events (shift_id, employee_id, operation_id, pallet_id, operation_version, good_qty, defect_qty, event_type, scanned_at)
            VALUES (@ShiftId, @EmployeeId, @OperationId, @PalletId, @OperationVersion, @GoodQty, @DefectQty, 'scan', @ScannedAt)
            RETURNING id;
            """;

        await using var connection = await OpenConnectionAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<long>(new CommandDefinition(
            sql,
            new
            {
                ShiftId = shiftId,
                EmployeeId = employeeId,
                OperationId = operationId,
                PalletId = palletId,
                OperationVersion = operationVersion,
                GoodQty = goodQty,
                DefectQty = defectQty,
                ScannedAt = scannedAt.UtcDateTime
            },
            cancellationToken: cancellationToken));
    }

    public Task<AtomicScanResult> RecordPalletScanAtomicAsync(
        int shiftId,
        Employee employee,
        Operation operation,
        string palletQrCode,
        decimal defectQty,
        decimal? overrideGoodQty,
        DateTimeOffset scannedAt,
        CancellationToken cancellationToken = default) =>
        RecordPalletScanAtomicAsync(
            shiftId,
            employee,
            operation,
            palletQrCode,
            defectQty,
            overrideGoodQty,
            scannedAt,
            defectReasonCode: null,
            palletFlowPolicy: null,
            defectDispositionPolicy: null,
            factoryProfile: null,
            cancellationToken: cancellationToken);

    public async Task<AtomicScanResult> RecordPalletScanAtomicAsync(
        int shiftId,
        Employee employee,
        Operation operation,
        string palletQrCode,
        decimal defectQty,
        decimal? overrideGoodQty,
        DateTimeOffset scannedAt,
        string? defectReasonCode,
        IPalletFlowPolicy? palletFlowPolicy,
        IDefectDispositionPolicy? defectDispositionPolicy,
        FactoryProfile? factoryProfile,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        const string activeAuxSql = """
            SELECT id
            FROM auxiliary_work_logs
            WHERE shift_id = @ShiftId
              AND employee_id = @EmployeeId
              AND status = 'in_progress'
            LIMIT 1;
            """;

        var activeAuxId = await connection.ExecuteScalarAsync<long?>(new CommandDefinition(
            activeAuxSql,
            new { ShiftId = shiftId, EmployeeId = employee.Id },
            transaction: transaction,
            cancellationToken: cancellationToken));

        if (activeAuxId.HasValue)
        {
            return new AtomicScanResult(
                false,
                "ACTIVE_AUX_SESSION",
                "Завершіть активну допоміжну задачу перед скануванням палет.",
                0,
                0m,
                0m,
                null);
        }

        const string lockPalletSql = """
            SELECT
                id AS Id,
                qr_code AS QrCode,
                product_id AS ProductId,
                planned_qty AS PlannedQty,
                status AS Status,
                last_completed_order AS LastCompletedOrder,
                available_qty AS AvailableQty
            FROM pallets
            WHERE UPPER(qr_code) = UPPER(@QrCode)
            FOR UPDATE;
            """;

        var pallet = await connection.QuerySingleOrDefaultAsync<Pallet>(new CommandDefinition(
            lockPalletSql,
            new { QrCode = palletQrCode.Trim() },
            transaction: transaction,
            cancellationToken: cancellationToken));

        if (pallet is null)
        {
            return new AtomicScanResult(
                false,
                "NOT_FOUND",
                $"Палету {palletQrCode} не знайдено.",
                0,
                0m,
                0m,
                null);
        }

        const string activeCompletingScanSql = """
            SELECT EXISTS (
                SELECT 1
                FROM scan_events s
                WHERE s.pallet_id = @PalletId
                  AND s.operation_id = @OperationId
                  AND s.event_type IN ('scan', 'rescan')
                  AND NOT EXISTS (
                      SELECT 1
                      FROM scan_events r
                      WHERE r.reversed_event_id = s.id
                        AND r.event_type = 'reversal'
                  )
            );
            """;

        var duplicateExists = await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
            activeCompletingScanSql,
            new { PalletId = pallet.Id, OperationId = operation.Id },
            transaction: transaction,
            cancellationToken: cancellationToken));

        if (duplicateExists)
        {
            return new AtomicScanResult(
                false,
                "DUPLICATE_SCAN",
                $"Палета {pallet.QrCode} вже була проведена по операції {operation.Code}.",
                0,
                0m,
                0m,
                null);
        }

        if (string.Equals(pallet.Status, "sold", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(pallet.Status, "scrapped", StringComparison.OrdinalIgnoreCase))
        {
            return new AtomicScanResult(
                false,
                "PALLET_CLOSED",
                $"Палета {pallet.QrCode} закрита (статус '{pallet.Status}'). Подальші операції заборонені.",
                0,
                0m,
                0m,
                null);
        }

        var hasCustomRoute = await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
            "SELECT EXISTS (SELECT 1 FROM product_routes WHERE product_id = @ProductId);",
            new { pallet.ProductId },
            transaction: transaction,
            cancellationToken: cancellationToken));

        Operation? nextOperation;
        if (hasCustomRoute)
        {
            const string nextCustomOperationSql = """
                SELECT
                    op.id AS Id,
                    op.code AS Code,
                    op.name AS Name,
                    pr.step_order AS SequenceOrder,
                    op.norm_per_hour AS NormPerHour,
                    op.kpi_weight AS KpiWeight,
                    op.is_packing AS IsPacking,
                    op.is_final_sale AS IsFinalSale,
                    op.version AS Version,
                    op.is_active AS IsActive,
                    CASE
                        WHEN (op.rules_json->>'min_seconds_between_scans') ~ '^\d+$'
                        THEN (op.rules_json->>'min_seconds_between_scans')::int
                        ELSE NULL
                    END AS MinSecondsBetweenScans,
                    op.workstation_type_id AS WorkstationTypeId,
                    wt.code AS WorkstationTypeCode,
                    wt.name AS WorkstationTypeName
                FROM product_routes pr
                JOIN operations op ON op.id = pr.operation_id
                LEFT JOIN workstation_types wt ON wt.id = op.workstation_type_id
                WHERE pr.product_id = @ProductId
                  AND op.is_active = TRUE
                  AND pr.step_order > @LastCompletedOrder
                ORDER BY pr.step_order ASC
                LIMIT 1;
                """;

            nextOperation = await connection.QuerySingleOrDefaultAsync<Operation>(new CommandDefinition(
                nextCustomOperationSql,
                new { pallet.ProductId, pallet.LastCompletedOrder },
                transaction: transaction,
                cancellationToken: cancellationToken));
        }
        else
        {
            const string nextOperationSql = """
                SELECT
                    op.id AS Id,
                    op.code AS Code,
                    op.name AS Name,
                    op.sequence_order AS SequenceOrder,
                    op.norm_per_hour AS NormPerHour,
                    op.kpi_weight AS KpiWeight,
                    op.is_packing AS IsPacking,
                    op.is_final_sale AS IsFinalSale,
                    op.version AS Version,
                    op.is_active AS IsActive,
                    CASE
                        WHEN (op.rules_json->>'min_seconds_between_scans') ~ '^\d+$'
                        THEN (op.rules_json->>'min_seconds_between_scans')::int
                        ELSE NULL
                    END AS MinSecondsBetweenScans,
                    op.workstation_type_id AS WorkstationTypeId,
                    wt.code AS WorkstationTypeCode,
                    wt.name AS WorkstationTypeName
                FROM operations op
                LEFT JOIN workstation_types wt ON wt.id = op.workstation_type_id
                WHERE op.is_active = TRUE
                  AND op.sequence_order > @LastCompletedOrder
                ORDER BY op.sequence_order ASC, op.id ASC
                LIMIT 1;
                """;

            nextOperation = await connection.QuerySingleOrDefaultAsync<Operation>(new CommandDefinition(
                nextOperationSql,
                new { pallet.LastCompletedOrder },
                transaction: transaction,
                cancellationToken: cancellationToken));
        }

        if (nextOperation is null || nextOperation.Id != operation.Id)
        {
            var expectedMessage = nextOperation is null
                ? $"Для палети {pallet.QrCode} більше немає доступних етапів маршруту."
                : $"Порушення техмаршруту для палети {pallet.QrCode}: очікується операція {nextOperation.Code} ({nextOperation.Name}), а не {operation.Code}.";
            return new AtomicScanResult(false, "ROUTE_VIOLATION", expectedMessage, 0, 0m, 0m, null);
        }

        if (operation.IsFinalSale && !string.Equals(pallet.Status, "packed", StringComparison.OrdinalIgnoreCase))
        {
            return new AtomicScanResult(
                false,
                "NOT_PACKED",
                $"Палета {pallet.QrCode} має статус '{pallet.Status}'. Для ПРОДАНО потрібен статус 'packed'.",
                0,
                0m,
                0m,
                null);
        }

        var effectiveProfile = factoryProfile ?? FactoryPresets.StandardConveyor;
        var effectiveDefectPolicy = defectDispositionPolicy ?? new ScrapOnlyDefectPolicy();
        var effectiveFlowPolicy = palletFlowPolicy ?? new SingleScanPalletFlowPolicy();
        var availableQty = pallet.EffectiveAvailableQty;
        var normalizedReasonCode = string.IsNullOrWhiteSpace(defectReasonCode) ? null : defectReasonCode.Trim();

        var defectDisposition = effectiveDefectPolicy.Evaluate(
            defectQty,
            availableQty,
            effectiveProfile.EnableRework,
            effectiveProfile.RequireDefectReason,
            normalizedReasonCode);

        if (!defectDisposition.IsValid)
        {
            var errorCode = MapQuantityErrorCode(defectDisposition.ErrorCode);
            return new AtomicScanResult(
                false,
                errorCode,
                defectDisposition.ErrorMessage,
                0,
                0m,
                0m,
                null);
        }

        var flowDecision = effectiveFlowPolicy.Evaluate(
            pallet,
            availableQty,
            defectQty,
            overrideGoodQty,
            effectiveProfile.AllowPartialPalletScans);

        if (!flowDecision.IsValid)
        {
            var errorCode = MapQuantityErrorCode(flowDecision.ErrorCode);
            return new AtomicScanResult(
                false,
                errorCode,
                flowDecision.ErrorMessage,
                0,
                0m,
                0m,
                null);
        }

        string eventType;
        if (!flowDecision.CompletesStage)
        {
            eventType = "partial_scan";
        }
        else
        {
            const string priorScanSql = """
                SELECT EXISTS (
                    SELECT 1
                    FROM scan_events
                    WHERE pallet_id = @PalletId
                      AND operation_id = @OperationId
                      AND event_type = 'scan'
                );
                """;

            var hasPriorScan = await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
                priorScanSql,
                new { PalletId = pallet.Id, OperationId = operation.Id },
                transaction: transaction,
                cancellationToken: cancellationToken));

            eventType = hasPriorScan ? "rescan" : "scan";
        }

        const string insertSql = """
            INSERT INTO scan_events (
                shift_id,
                employee_id,
                operation_id,
                pallet_id,
                operation_version,
                good_qty,
                defect_qty,
                event_type,
                reason_code,
                actor_name,
                scanned_at
            )
            VALUES (
                @ShiftId,
                @EmployeeId,
                @OperationId,
                @PalletId,
                @OperationVersion,
                @GoodQty,
                @DefectQty,
                @EventType,
                @ReasonCode,
                @ActorName,
                @ScannedAt
            )
            RETURNING id;
            """;

        long scanEventId;
        try
        {
            scanEventId = await connection.ExecuteScalarAsync<long>(new CommandDefinition(
                insertSql,
                new
                {
                    ShiftId = shiftId,
                    EmployeeId = employee.Id,
                    OperationId = operation.Id,
                    PalletId = pallet.Id,
                    OperationVersion = operation.Version,
                    GoodQty = flowDecision.GoodQty,
                    DefectQty = defectQty,
                    EventType = eventType,
                    ReasonCode = normalizedReasonCode,
                    ActorName = employee.BadgeCode,
                    ScannedAt = scannedAt.UtcDateTime
                },
                transaction: transaction,
                cancellationToken: cancellationToken));
        }
        catch (PostgresException postgresException) when (postgresException.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new AtomicScanResult(
                false,
                "DUPLICATE_SCAN",
                $"Палета {pallet.QrCode} вже була проведена по операції {operation.Code}.",
                0,
                0m,
                0m,
                null);
        }

        if (!flowDecision.CompletesStage)
        {
            const string updatePartialPalletSql = """
                UPDATE pallets
                SET available_qty = GREATEST(0, available_qty - (@GoodQty + @DefectQty)),
                    updated_at = NOW()
                WHERE id = @PalletId;
                """;

            await connection.ExecuteAsync(new CommandDefinition(
                updatePartialPalletSql,
                new
                {
                    PalletId = pallet.Id,
                    GoodQty = flowDecision.GoodQty,
                    DefectQty = defectQty
                },
                transaction: transaction,
                cancellationToken: cancellationToken));
        }

        if (defectDisposition.QueueForRework && defectDisposition.ReworkQty > 0m)
        {
            const string insertReworkSql = """
                INSERT INTO rework_queue (
                    pallet_id,
                    source_scan_event_id,
                    operation_id,
                    qty,
                    defect_reason_code,
                    status
                )
                VALUES (
                    @PalletId,
                    @SourceScanEventId,
                    @OperationId,
                    @Qty,
                    @DefectReasonCode,
                    'pending'
                );
                """;

            await connection.ExecuteAsync(new CommandDefinition(
                insertReworkSql,
                new
                {
                    PalletId = pallet.Id,
                    SourceScanEventId = scanEventId,
                    OperationId = operation.Id,
                    Qty = defectDisposition.ReworkQty,
                    DefectReasonCode = normalizedReasonCode
                },
                transaction: transaction,
                cancellationToken: cancellationToken));
        }

        SaleEntry? sale = null;
        if (flowDecision.CompletesStage && operation.IsFinalSale && flowDecision.GoodQty > 0m)
        {
            const string saleSql = """
                SELECT
                    id AS Id,
                    scan_event_id AS ScanEventId,
                    pallet_id AS PalletId,
                    product_id AS ProductId,
                    shift_id AS ShiftId,
                    sold_qty AS SoldQty,
                    unit_cost AS UnitCost,
                    unit_price AS UnitPrice,
                    revenue AS Revenue,
                    profit AS Profit,
                    sold_at AS SoldAt
                FROM sales_ledger
                WHERE scan_event_id = @ScanEventId
                LIMIT 1;
                """;

            sale = await connection.QuerySingleOrDefaultAsync<SaleEntry>(new CommandDefinition(
                saleSql,
                new { ScanEventId = scanEventId },
                transaction: transaction,
                cancellationToken: cancellationToken));
        }

        await transaction.CommitAsync(cancellationToken);
        return new AtomicScanResult(true, null, null, scanEventId, flowDecision.GoodQty, defectQty, sale);
    }

    public async Task<IReadOnlyList<RecentScanEventDto>> GetRecentShiftScansAsync(
        int shiftId,
        int limit = 50,
        CancellationToken cancellationToken = default)
    {
        var clampedLimit = Math.Clamp(limit, 1, 200);
        const string sql = """
            SELECT
                s.id AS Id,
                s.shift_id AS ShiftId,
                s.employee_id AS EmployeeId,
                e.badge_code AS BadgeCode,
                e.full_name AS EmployeeName,
                s.operation_id AS OperationId,
                op.code AS OperationCode,
                s.pallet_id AS PalletId,
                p.qr_code AS PalletQrCode,
                s.good_qty AS GoodQty,
                s.defect_qty AS DefectQty,
                s.event_type AS EventType,
                s.reversed_event_id AS ReversedEventId,
                s.reason_code AS ReasonCode,
                s.scanned_at AS ScannedAt,
                EXISTS (
                    SELECT 1
                    FROM scan_events r
                    WHERE r.reversed_event_id = s.id
                      AND r.event_type = 'reversal'
                ) AS IsReversed
            FROM scan_events s
            JOIN employees e ON e.id = s.employee_id
            JOIN operations op ON op.id = s.operation_id
            JOIN pallets p ON p.id = s.pallet_id
            WHERE s.shift_id = @ShiftId
            ORDER BY s.scanned_at DESC, s.id DESC
            LIMIT @Limit;
            """;

        await using var connection = await OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<RecentScanEventDto>(new CommandDefinition(
            sql,
            new { ShiftId = shiftId, Limit = clampedLimit },
            cancellationToken: cancellationToken));
        return rows.AsList();
    }

    public async Task<ReverseScanResult> ReverseScanEventAtomicAsync(
        long scanEventId,
        string reversedBy,
        string reasonCode,
        DateTimeOffset reversedAt,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        const string lockTargetSql = """
            SELECT
                id AS Id,
                shift_id AS ShiftId,
                employee_id AS EmployeeId,
                operation_id AS OperationId,
                pallet_id AS PalletId,
                operation_version AS OperationVersion,
                good_qty AS GoodQty,
                defect_qty AS DefectQty,
                event_type AS EventType
            FROM scan_events
            WHERE id = @ScanEventId
            FOR UPDATE;
            """;

        var target = await connection.QuerySingleOrDefaultAsync<ScanEventRow>(new CommandDefinition(
            lockTargetSql,
            new { ScanEventId = scanEventId },
            transaction: transaction,
            cancellationToken: cancellationToken));

        if (target is null)
        {
            return new ReverseScanResult(false, "NOT_FOUND", $"Подію сканування #{scanEventId} не знайдено.", null, null, null);
        }

        if (target.EventType is not ("scan" or "rescan" or "partial_scan"))
        {
            return new ReverseScanResult(false, "NOT_REVERSIBLE", $"Подію типу '{target.EventType}' не можна скасувати.", null, null, null);
        }

        const string lockPalletSql = """
            SELECT
                id AS Id,
                qr_code AS QrCode,
                product_id AS ProductId,
                planned_qty AS PlannedQty,
                status AS Status,
                last_completed_order AS LastCompletedOrder,
                available_qty AS AvailableQty
            FROM pallets
            WHERE id = @PalletId
            FOR UPDATE;
            """;

        var pallet = await connection.QuerySingleAsync<Pallet>(new CommandDefinition(
            lockPalletSql,
            new { target.PalletId },
            transaction: transaction,
            cancellationToken: cancellationToken));

        if (string.Equals(pallet.Status, "sold", StringComparison.OrdinalIgnoreCase))
        {
            return new ReverseScanResult(false, "SALE_IMMUTABLE", $"Палета {pallet.QrCode} вже продана. Скасування заборонено.", null, null, null);
        }

        const string alreadyReversedSql = """
            SELECT EXISTS (
                SELECT 1
                FROM scan_events
                WHERE reversed_event_id = @ScanEventId
                  AND event_type = 'reversal'
            );
            """;

        var alreadyReversed = await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
            alreadyReversedSql,
            new { ScanEventId = scanEventId },
            transaction: transaction,
            cancellationToken: cancellationToken));

        if (alreadyReversed)
        {
            return new ReverseScanResult(false, "ALREADY_REVERSED", $"Подію сканування #{scanEventId} вже скасовано.", null, null, null);
        }

        const string insertReversalSql = """
            INSERT INTO scan_events (
                shift_id,
                employee_id,
                operation_id,
                pallet_id,
                operation_version,
                good_qty,
                defect_qty,
                event_type,
                reversed_event_id,
                reason_code,
                actor_name,
                scanned_at
            )
            VALUES (
                @ShiftId,
                @EmployeeId,
                @OperationId,
                @PalletId,
                @OperationVersion,
                @GoodQty,
                @DefectQty,
                'reversal',
                @ReversedEventId,
                @ReasonCode,
                @ActorName,
                @ScannedAt
            )
            RETURNING id;
            """;

        long reversalId;
        try
        {
            reversalId = await connection.ExecuteScalarAsync<long>(new CommandDefinition(
                insertReversalSql,
                new
                {
                    target.ShiftId,
                    target.EmployeeId,
                    target.OperationId,
                    target.PalletId,
                    target.OperationVersion,
                    target.GoodQty,
                    target.DefectQty,
                    ReversedEventId = target.Id,
                    ReasonCode = reasonCode.Trim(),
                    ActorName = reversedBy.Trim(),
                    ScannedAt = reversedAt.UtcDateTime
                },
                transaction: transaction,
                cancellationToken: cancellationToken));
        }
        catch (PostgresException postgresException) when (postgresException.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new ReverseScanResult(false, "ALREADY_REVERSED", $"Подію сканування #{scanEventId} вже скасовано.", null, null, null);
        }

        const string cancelPendingReworkSql = """
            UPDATE rework_queue
            SET status = 'scrapped',
                resolved_by = @ActorName,
                resolved_at = @ReversedAt
            WHERE source_scan_event_id = @ScanEventId
              AND status = 'pending';
            """;

        await connection.ExecuteAsync(new CommandDefinition(
            cancelPendingReworkSql,
            new
            {
                ScanEventId = target.Id,
                ActorName = reversedBy.Trim(),
                ReversedAt = reversedAt.UtcDateTime
            },
            transaction: transaction,
            cancellationToken: cancellationToken));

        const string remainingEventsSql = """
            SELECT
                se.id AS Id,
                se.event_type AS EventType,
                se.good_qty AS GoodQty,
                se.defect_qty AS DefectQty,
                COALESCE(pr.step_order, op.sequence_order) AS StepOrder,
                op.is_packing AS IsPacking,
                op.is_final_sale AS IsFinalSale
            FROM scan_events se
            JOIN operations op ON op.id = se.operation_id
            LEFT JOIN product_routes pr
                ON pr.product_id = @ProductId
               AND pr.operation_id = se.operation_id
            WHERE se.pallet_id = @PalletId
              AND se.event_type IN ('scan', 'rescan', 'partial_scan', 'rework_return')
              AND NOT EXISTS (
                  SELECT 1
                  FROM scan_events r
                  WHERE r.reversed_event_id = se.id
                    AND r.event_type = 'reversal'
              )
            ORDER BY COALESCE(pr.step_order, op.sequence_order) ASC, se.id ASC;
            """;

        var remainingEvents = (await connection.QueryAsync<PalletHistoryEventRow>(new CommandDefinition(
            remainingEventsSql,
            new { PalletId = pallet.Id, pallet.ProductId },
            transaction: transaction,
            cancellationToken: cancellationToken))).AsList();

        var lastCompleting = remainingEvents
            .Where(item => item.EventType is "scan" or "rescan")
            .LastOrDefault();

        int newLastCompletedOrder;
        string newStatus;
        decimal newAvailableQty;

        if (lastCompleting is null)
        {
            newLastCompletedOrder = 0;
            newStatus = "in_production";
            var unreversedPartialSum = remainingEvents
                .Where(item => item.EventType == "partial_scan")
                .Sum(item => item.GoodQty + item.DefectQty);
            var reworkReturnSum = remainingEvents
                .Where(item => item.EventType == "rework_return")
                .Sum(item => item.GoodQty);
            newAvailableQty = Math.Max(0m, pallet.PlannedQty - unreversedPartialSum + reworkReturnSum);
        }
        else
        {
            newLastCompletedOrder = lastCompleting.StepOrder;
            newStatus = lastCompleting.GoodQty == 0m
                ? "scrapped"
                : lastCompleting.IsPacking
                    ? "packed"
                    : "in_production";
            var partialAfterSum = remainingEvents
                .Where(item => item.EventType == "partial_scan" && item.Id > lastCompleting.Id)
                .Sum(item => item.GoodQty + item.DefectQty);
            var reworkAfterSum = remainingEvents
                .Where(item => item.EventType == "rework_return" && item.Id > lastCompleting.Id)
                .Sum(item => item.GoodQty);
            newAvailableQty = Math.Max(0m, lastCompleting.GoodQty - partialAfterSum + reworkAfterSum);
        }

        const string updatePalletSql = """
            UPDATE pallets
            SET last_completed_order = @LastCompletedOrder,
                available_qty = @AvailableQty,
                status = @Status,
                updated_at = NOW()
            WHERE id = @PalletId;
            """;

        await connection.ExecuteAsync(new CommandDefinition(
            updatePalletSql,
            new
            {
                PalletId = pallet.Id,
                LastCompletedOrder = newLastCompletedOrder,
                AvailableQty = newAvailableQty,
                Status = newStatus
            },
            transaction: transaction,
            cancellationToken: cancellationToken));

        await transaction.CommitAsync(cancellationToken);
        return new ReverseScanResult(true, null, null, reversalId, target.Id, target.ShiftId);
    }

    public async Task<EmployeeShiftAttendance> CheckInEmployeeAsync(
        int shiftId,
        int employeeId,
        DateTimeOffset checkedInAt,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            INSERT INTO employee_shift_attendance (shift_id, employee_id, checked_in_at, checked_out_at)
            VALUES (@ShiftId, @EmployeeId, @CheckedInAt, NULL)
            ON CONFLICT (shift_id, employee_id)
            DO UPDATE SET checked_out_at = NULL
            RETURNING
                id AS Id,
                shift_id AS ShiftId,
                employee_id AS EmployeeId,
                checked_in_at AS CheckedInAt,
                checked_out_at AS CheckedOutAt;
            """;

        await using var connection = await OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleAsync<EmployeeShiftAttendance>(new CommandDefinition(
            sql,
            new
            {
                ShiftId = shiftId,
                EmployeeId = employeeId,
                CheckedInAt = checkedInAt.UtcDateTime
            },
            cancellationToken: cancellationToken));
    }

    public async Task<EmployeeShiftAttendance?> CheckOutEmployeeAsync(
        int shiftId,
        int employeeId,
        DateTimeOffset checkedOutAt,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            UPDATE employee_shift_attendance
            SET checked_out_at = @CheckedOutAt
            WHERE shift_id = @ShiftId
              AND employee_id = @EmployeeId
            RETURNING
                id AS Id,
                shift_id AS ShiftId,
                employee_id AS EmployeeId,
                checked_in_at AS CheckedInAt,
                checked_out_at AS CheckedOutAt;
            """;

        await using var connection = await OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<EmployeeShiftAttendance>(new CommandDefinition(
            sql,
            new
            {
                ShiftId = shiftId,
                EmployeeId = employeeId,
                CheckedOutAt = checkedOutAt.UtcDateTime
            },
            cancellationToken: cancellationToken));
    }

    public async Task<IReadOnlyList<EmployeeShiftAttendance>> GetShiftAttendanceAsync(
        int shiftId,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                id AS Id,
                shift_id AS ShiftId,
                employee_id AS EmployeeId,
                checked_in_at AS CheckedInAt,
                checked_out_at AS CheckedOutAt
            FROM employee_shift_attendance
            WHERE shift_id = @ShiftId
            ORDER BY checked_in_at, id;
            """;

        await using var connection = await OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<EmployeeShiftAttendance>(new CommandDefinition(
            sql,
            new { ShiftId = shiftId },
            cancellationToken: cancellationToken));
        return rows.AsList();
    }

    public async Task<IReadOnlyList<ShopDowntimeLog>> GetActiveDowntimeAsync(
        int shiftId,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                id AS Id,
                shift_id AS ShiftId,
                workstation_type_id AS WorkstationTypeId,
                reason_code AS ReasonCode,
                reason_text AS ReasonText,
                started_at AS StartedAt,
                ended_at AS EndedAt,
                started_by AS StartedBy,
                ended_by AS EndedBy,
                status AS Status
            FROM shop_downtime_logs
            WHERE shift_id = @ShiftId
              AND status = 'active'
            ORDER BY started_at DESC, id DESC;
            """;

        await using var connection = await OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<ShopDowntimeLog>(new CommandDefinition(
            sql,
            new { ShiftId = shiftId },
            cancellationToken: cancellationToken));
        return rows.AsList();
    }

    public async Task<IReadOnlyList<ShopDowntimeLog>> GetShiftDowntimeLogsAsync(
        int shiftId,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                id AS Id,
                shift_id AS ShiftId,
                workstation_type_id AS WorkstationTypeId,
                reason_code AS ReasonCode,
                reason_text AS ReasonText,
                started_at AS StartedAt,
                ended_at AS EndedAt,
                started_by AS StartedBy,
                ended_by AS EndedBy,
                status AS Status
            FROM shop_downtime_logs
            WHERE shift_id = @ShiftId
            ORDER BY started_at DESC, id DESC;
            """;

        await using var connection = await OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<ShopDowntimeLog>(new CommandDefinition(
            sql,
            new { ShiftId = shiftId },
            cancellationToken: cancellationToken));
        return rows.AsList();
    }

    public async Task<ShopDowntimeLog> StartDowntimeAsync(
        int shiftId,
        int? workstationTypeId,
        string reasonCode,
        string reasonText,
        string startedBy,
        DateTimeOffset startedAt,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            INSERT INTO shop_downtime_logs (
                shift_id,
                workstation_type_id,
                reason_code,
                reason_text,
                started_at,
                started_by,
                status
            )
            VALUES (
                @ShiftId,
                @WorkstationTypeId,
                @ReasonCode,
                @ReasonText,
                @StartedAt,
                @StartedBy,
                'active'
            )
            RETURNING
                id AS Id,
                shift_id AS ShiftId,
                workstation_type_id AS WorkstationTypeId,
                reason_code AS ReasonCode,
                reason_text AS ReasonText,
                started_at AS StartedAt,
                ended_at AS EndedAt,
                started_by AS StartedBy,
                ended_by AS EndedBy,
                status AS Status;
            """;

        await using var connection = await OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleAsync<ShopDowntimeLog>(new CommandDefinition(
            sql,
            new
            {
                ShiftId = shiftId,
                WorkstationTypeId = workstationTypeId,
                ReasonCode = reasonCode.Trim(),
                ReasonText = reasonText.Trim(),
                StartedAt = startedAt.UtcDateTime,
                StartedBy = startedBy.Trim()
            },
            cancellationToken: cancellationToken));
    }

    public async Task<ShopDowntimeLog?> StopDowntimeAsync(
        long downtimeId,
        string endedBy,
        DateTimeOffset endedAt,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            UPDATE shop_downtime_logs
            SET ended_at = @EndedAt,
                ended_by = @EndedBy,
                status = 'resolved'
            WHERE id = @DowntimeId
              AND status = 'active'
            RETURNING
                id AS Id,
                shift_id AS ShiftId,
                workstation_type_id AS WorkstationTypeId,
                reason_code AS ReasonCode,
                reason_text AS ReasonText,
                started_at AS StartedAt,
                ended_at AS EndedAt,
                started_by AS StartedBy,
                ended_by AS EndedBy,
                status AS Status;
            """;

        await using var connection = await OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<ShopDowntimeLog>(new CommandDefinition(
            sql,
            new
            {
                DowntimeId = downtimeId,
                EndedAt = endedAt.UtcDateTime,
                EndedBy = endedBy.Trim()
            },
            cancellationToken: cancellationToken));
    }

    public async Task<IReadOnlyList<ReworkQueueItem>> GetReworkQueueAsync(
        string? status = "pending",
        CancellationToken cancellationToken = default)
    {
        var normalizedStatus = string.IsNullOrWhiteSpace(status) ? null : status.Trim().ToLowerInvariant();
        const string sql = """
            SELECT
                rq.id AS Id,
                rq.pallet_id AS PalletId,
                p.qr_code AS PalletQrCode,
                rq.source_scan_event_id AS SourceScanEventId,
                rq.operation_id AS OperationId,
                op.code AS OperationCode,
                rq.qty AS Qty,
                rq.defect_reason_code AS DefectReasonCode,
                rq.status AS Status,
                rq.resolved_by AS ResolvedBy,
                rq.created_at AS CreatedAt,
                rq.resolved_at AS ResolvedAt
            FROM rework_queue rq
            JOIN pallets p ON p.id = rq.pallet_id
            JOIN operations op ON op.id = rq.operation_id
            WHERE (@Status IS NULL OR rq.status = @Status)
            ORDER BY rq.created_at ASC, rq.id ASC;
            """;

        await using var connection = await OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<ReworkQueueItem>(new CommandDefinition(
            sql,
            new { Status = normalizedStatus },
            cancellationToken: cancellationToken));
        return rows.AsList();
    }

    public async Task<ReworkResolutionResult> ResolveReworkItemAtomicAsync(
        long reworkId,
        bool repaired,
        string resolvedBy,
        DateTimeOffset resolvedAt,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        const string lockReworkSql = """
            SELECT
                rq.id AS Id,
                rq.pallet_id AS PalletId,
                p.qr_code AS PalletQrCode,
                rq.source_scan_event_id AS SourceScanEventId,
                rq.operation_id AS OperationId,
                op.code AS OperationCode,
                op.version AS OperationVersion,
                se.employee_id AS SourceEmployeeId,
                rq.qty AS Qty,
                rq.defect_reason_code AS DefectReasonCode,
                rq.status AS Status
            FROM rework_queue rq
            JOIN pallets p ON p.id = rq.pallet_id
            JOIN operations op ON op.id = rq.operation_id
            JOIN scan_events se ON se.id = rq.source_scan_event_id
            WHERE rq.id = @ReworkId
            FOR UPDATE OF rq;
            """;

        var item = await connection.QuerySingleOrDefaultAsync<LockedReworkRow>(new CommandDefinition(
            lockReworkSql,
            new { ReworkId = reworkId },
            transaction: transaction,
            cancellationToken: cancellationToken));

        if (item is null)
        {
            return new ReworkResolutionResult(false, "NOT_FOUND", $"Запис доробки #{reworkId} не знайдено.", null, null);
        }

        if (!string.Equals(item.Status, "pending", StringComparison.OrdinalIgnoreCase))
        {
            return new ReworkResolutionResult(false, "ALREADY_RESOLVED", $"Запис доробки #{reworkId} вже оброблено.", null, null);
        }

        long? returnScanEventId = null;
        string targetStatus;

        if (repaired)
        {
            const string lockPalletSql = """
                SELECT status
                FROM pallets
                WHERE id = @PalletId
                FOR UPDATE;
                """;

            var palletStatus = await connection.ExecuteScalarAsync<string>(new CommandDefinition(
                lockPalletSql,
                new { item.PalletId },
                transaction: transaction,
                cancellationToken: cancellationToken));

            if (string.Equals(palletStatus, "sold", StringComparison.OrdinalIgnoreCase))
            {
                return new ReworkResolutionResult(false, "SALE_IMMUTABLE", $"Палета {item.PalletQrCode} вже продана. Повернення з доробки заборонено.", null, null);
            }

            const string activeShiftSql = """
                SELECT id
                FROM shifts
                WHERE is_active = TRUE
                ORDER BY shift_order
                LIMIT 1;
                """;

            var activeShiftId = await connection.ExecuteScalarAsync<int?>(new CommandDefinition(
                activeShiftSql,
                transaction: transaction,
                cancellationToken: cancellationToken))
                ?? throw new InvalidOperationException("No active shift found in database.");

            const string insertReturnSql = """
                INSERT INTO scan_events (
                    shift_id,
                    employee_id,
                    operation_id,
                    pallet_id,
                    operation_version,
                    good_qty,
                    defect_qty,
                    event_type,
                    reason_code,
                    actor_name,
                    scanned_at
                )
                VALUES (
                    @ShiftId,
                    @EmployeeId,
                    @OperationId,
                    @PalletId,
                    @OperationVersion,
                    @GoodQty,
                    0,
                    'rework_return',
                    'REWORK_RETURN',
                    @ActorName,
                    @ScannedAt
                )
                RETURNING id;
                """;

            returnScanEventId = await connection.ExecuteScalarAsync<long>(new CommandDefinition(
                insertReturnSql,
                new
                {
                    ShiftId = activeShiftId,
                    EmployeeId = item.SourceEmployeeId,
                    item.OperationId,
                    item.PalletId,
                    item.OperationVersion,
                    GoodQty = item.Qty,
                    ActorName = resolvedBy.Trim(),
                    ScannedAt = resolvedAt.UtcDateTime
                },
                transaction: transaction,
                cancellationToken: cancellationToken));

            const string updatePalletSql = """
                UPDATE pallets
                SET available_qty = available_qty + @Qty,
                    status = CASE WHEN status = 'scrapped' THEN 'in_production' ELSE status END,
                    updated_at = NOW()
                WHERE id = @PalletId;
                """;

            await connection.ExecuteAsync(new CommandDefinition(
                updatePalletSql,
                new { item.PalletId, item.Qty },
                transaction: transaction,
                cancellationToken: cancellationToken));

            targetStatus = "reworked";
        }
        else
        {
            targetStatus = "scrapped";
        }

        const string updateReworkSql = """
            UPDATE rework_queue
            SET status = @Status,
                resolved_by = @ResolvedBy,
                resolved_at = @ResolvedAt
            WHERE id = @ReworkId
            RETURNING
                id AS Id,
                pallet_id AS PalletId,
                @PalletQrCode AS PalletQrCode,
                source_scan_event_id AS SourceScanEventId,
                operation_id AS OperationId,
                @OperationCode AS OperationCode,
                qty AS Qty,
                defect_reason_code AS DefectReasonCode,
                status AS Status,
                resolved_by AS ResolvedBy,
                created_at AS CreatedAt,
                resolved_at AS ResolvedAt;
            """;

        var updatedItem = await connection.QuerySingleAsync<ReworkQueueItem>(new CommandDefinition(
            updateReworkSql,
            new
            {
                ReworkId = reworkId,
                Status = targetStatus,
                ResolvedBy = resolvedBy.Trim(),
                ResolvedAt = resolvedAt.UtcDateTime,
                item.PalletQrCode,
                item.OperationCode
            },
            transaction: transaction,
            cancellationToken: cancellationToken));

        await transaction.CommitAsync(cancellationToken);
        return new ReworkResolutionResult(true, null, null, updatedItem, returnScanEventId);
    }

    public async Task<SaleEntry?> GetSaleByScanEventIdAsync(long scanEventId, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                id AS Id,
                scan_event_id AS ScanEventId,
                pallet_id AS PalletId,
                product_id AS ProductId,
                shift_id AS ShiftId,
                sold_qty AS SoldQty,
                unit_cost AS UnitCost,
                unit_price AS UnitPrice,
                revenue AS Revenue,
                profit AS Profit,
                sold_at AS SoldAt
            FROM sales_ledger
            WHERE scan_event_id = @ScanEventId
            LIMIT 1;
            """;

        await using var connection = await OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<SaleEntry>(
            new CommandDefinition(sql, new { ScanEventId = scanEventId }, cancellationToken: cancellationToken));
    }

    public async Task<SalesSummary> GetSalesSummaryAsync(int? shiftId = null, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                COUNT(*)::int AS SoldPallets,
                COALESCE(SUM(sold_qty), 0)::numeric AS TotalUnitsSold,
                COALESCE(SUM(revenue), 0)::numeric AS TotalRevenue,
                COALESCE(SUM(profit), 0)::numeric AS TotalProfit
            FROM sales_ledger
            WHERE (@ShiftId IS NULL OR shift_id = @ShiftId);
            """;

        await using var connection = await OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleAsync<SalesSummary>(
            new CommandDefinition(sql, new { ShiftId = shiftId }, cancellationToken: cancellationToken));
    }

    public async Task<IReadOnlyList<AuxiliaryTask>> GetAuxiliaryTasksAsync(CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                id AS Id,
                code AS Code,
                name AS Name,
                is_micro_task AS IsMicroTask,
                fixed_minutes AS FixedMinutes,
                requires_approval AS RequiresApproval,
                is_active AS IsActive
            FROM auxiliary_task_catalog
            ORDER BY id;
            """;

        await using var connection = await OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<AuxiliaryTask>(new CommandDefinition(sql, cancellationToken: cancellationToken));
        return rows.AsList();
    }

    public async Task<AuxiliaryTask?> GetAuxiliaryTaskByCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                id AS Id,
                code AS Code,
                name AS Name,
                is_micro_task AS IsMicroTask,
                fixed_minutes AS FixedMinutes,
                requires_approval AS RequiresApproval,
                is_active AS IsActive
            FROM auxiliary_task_catalog
            WHERE UPPER(code) = UPPER(@Code)
            LIMIT 1;
            """;

        await using var connection = await OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<AuxiliaryTask>(
            new CommandDefinition(sql, new { Code = code.Trim() }, cancellationToken: cancellationToken));
    }

    public async Task<IReadOnlyList<AuxiliaryWorkLog>> GetShiftAuxiliaryLogsAsync(
        int shiftId,
        int? employeeId = null,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                id AS Id,
                shift_id AS ShiftId,
                employee_id AS EmployeeId,
                task_id AS TaskId,
                started_at AS StartedAt,
                ended_at AS EndedAt,
                duration_minutes AS DurationMinutes,
                status AS Status,
                approved_by AS ApprovedBy
            FROM auxiliary_work_logs
            WHERE shift_id = @ShiftId
              AND (@EmployeeId IS NULL OR employee_id = @EmployeeId)
            ORDER BY started_at, id;
            """;

        await using var connection = await OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<AuxiliaryWorkLog>(
            new CommandDefinition(sql, new { ShiftId = shiftId, EmployeeId = employeeId }, cancellationToken: cancellationToken));
        return rows.AsList();
    }

    public async Task<AuxiliaryWorkLog?> GetAuxiliaryLogByIdAsync(long logId, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                id AS Id,
                shift_id AS ShiftId,
                employee_id AS EmployeeId,
                task_id AS TaskId,
                started_at AS StartedAt,
                ended_at AS EndedAt,
                duration_minutes AS DurationMinutes,
                status AS Status,
                approved_by AS ApprovedBy
            FROM auxiliary_work_logs
            WHERE id = @LogId
            LIMIT 1;
            """;

        await using var connection = await OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<AuxiliaryWorkLog>(
            new CommandDefinition(sql, new { LogId = logId }, cancellationToken: cancellationToken));
    }

    public async Task<AuxiliaryWorkLog?> GetActiveAuxiliarySessionAsync(
        int shiftId,
        int employeeId,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                id AS Id,
                shift_id AS ShiftId,
                employee_id AS EmployeeId,
                task_id AS TaskId,
                started_at AS StartedAt,
                ended_at AS EndedAt,
                duration_minutes AS DurationMinutes,
                status AS Status,
                approved_by AS ApprovedBy
            FROM auxiliary_work_logs
            WHERE shift_id = @ShiftId
              AND employee_id = @EmployeeId
              AND status = 'in_progress'
            ORDER BY started_at DESC
            LIMIT 1;
            """;

        await using var connection = await OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<AuxiliaryWorkLog>(
            new CommandDefinition(sql, new { ShiftId = shiftId, EmployeeId = employeeId }, cancellationToken: cancellationToken));
    }

    public async Task<AuxiliaryWorkLog> StartAuxiliarySessionAsync(
        int shiftId,
        int employeeId,
        int taskId,
        DateTimeOffset startedAt,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            INSERT INTO auxiliary_work_logs (shift_id, employee_id, task_id, started_at, ended_at, duration_minutes, status)
            VALUES (@ShiftId, @EmployeeId, @TaskId, @StartedAt, NULL, 0, 'in_progress')
            RETURNING
                id AS Id,
                shift_id AS ShiftId,
                employee_id AS EmployeeId,
                task_id AS TaskId,
                started_at AS StartedAt,
                ended_at AS EndedAt,
                duration_minutes AS DurationMinutes,
                status AS Status,
                approved_by AS ApprovedBy;
            """;

        await using var connection = await OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleAsync<AuxiliaryWorkLog>(new CommandDefinition(
            sql,
            new
            {
                ShiftId = shiftId,
                EmployeeId = employeeId,
                TaskId = taskId,
                StartedAt = startedAt.UtcDateTime
            },
            cancellationToken: cancellationToken));
    }

    public async Task<AuxiliaryWorkLog?> CompleteAuxiliarySessionAsync(
        long logId,
        DateTimeOffset endedAt,
        decimal durationMinutes,
        string status,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            UPDATE auxiliary_work_logs
            SET ended_at = @EndedAt,
                duration_minutes = @DurationMinutes,
                status = @Status
            WHERE id = @LogId
              AND status = 'in_progress'
            RETURNING
                id AS Id,
                shift_id AS ShiftId,
                employee_id AS EmployeeId,
                task_id AS TaskId,
                started_at AS StartedAt,
                ended_at AS EndedAt,
                duration_minutes AS DurationMinutes,
                status AS Status,
                approved_by AS ApprovedBy;
            """;

        await using var connection = await OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<AuxiliaryWorkLog>(new CommandDefinition(
            sql,
            new
            {
                LogId = logId,
                EndedAt = endedAt.UtcDateTime,
                DurationMinutes = durationMinutes,
                Status = status
            },
            cancellationToken: cancellationToken));
    }

    public async Task<AuxiliaryOperationResult> CompleteAuxiliarySessionAtomicAsync(
        int shiftId,
        int employeeId,
        DateTimeOffset endedAt,
        decimal standardShiftHours,
        IAuxiliaryTimeBoxPolicy timeBoxPolicy,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT id FROM employees WHERE id = @EmployeeId FOR UPDATE;",
            new { EmployeeId = employeeId },
            transaction: transaction,
            cancellationToken: cancellationToken));

        const string activeSql = """
            SELECT
                id AS Id,
                shift_id AS ShiftId,
                employee_id AS EmployeeId,
                task_id AS TaskId,
                started_at AS StartedAt,
                ended_at AS EndedAt,
                duration_minutes AS DurationMinutes,
                status AS Status,
                approved_by AS ApprovedBy
            FROM auxiliary_work_logs
            WHERE shift_id = @ShiftId
              AND employee_id = @EmployeeId
              AND status = 'in_progress'
            ORDER BY started_at DESC
            LIMIT 1
            FOR UPDATE;
            """;

        var activeSession = await connection.QuerySingleOrDefaultAsync<AuxiliaryWorkLog>(new CommandDefinition(
            activeSql,
            new { ShiftId = shiftId, EmployeeId = employeeId },
            transaction: transaction,
            cancellationToken: cancellationToken));

        if (activeSession is null)
        {
            return new AuxiliaryOperationResult(null, "NO_ACTIVE_SESSION", "У працівника немає активної сесії.");
        }

        const string taskSql = """
            SELECT
                id AS Id,
                code AS Code,
                name AS Name,
                is_micro_task AS IsMicroTask,
                fixed_minutes AS FixedMinutes,
                requires_approval AS RequiresApproval,
                is_active AS IsActive
            FROM auxiliary_task_catalog
            WHERE id = @TaskId
            LIMIT 1;
            """;

        var task = await connection.QuerySingleAsync<AuxiliaryTask>(new CommandDefinition(
            taskSql,
            new { activeSession.TaskId },
            transaction: transaction,
            cancellationToken: cancellationToken));

        const string usedMinutesSql = """
            SELECT COALESCE(SUM(duration_minutes), 0)::numeric
            FROM auxiliary_work_logs
            WHERE shift_id = @ShiftId
              AND employee_id = @EmployeeId
              AND id <> @ExcludeId
              AND status NOT IN ('rejected', 'in_progress');
            """;

        var existingMinutes = await connection.ExecuteScalarAsync<decimal>(new CommandDefinition(
            usedMinutesSql,
            new { ShiftId = shiftId, EmployeeId = employeeId, ExcludeId = activeSession.Id },
            transaction: transaction,
            cancellationToken: cancellationToken));

        var durationMinutes = Math.Max(0.01m, Math.Round((decimal)(endedAt - activeSession.StartedAt).TotalMinutes, 2));
        var status = EarnedHoursCalculator.DetermineAuxiliaryStatus(
            task,
            existingMinutes,
            durationMinutes,
            standardShiftHours,
            timeBoxPolicy);

        const string updateSql = """
            UPDATE auxiliary_work_logs
            SET ended_at = @EndedAt,
                duration_minutes = @DurationMinutes,
                status = @Status
            WHERE id = @LogId
              AND status = 'in_progress'
            RETURNING
                id AS Id,
                shift_id AS ShiftId,
                employee_id AS EmployeeId,
                task_id AS TaskId,
                started_at AS StartedAt,
                ended_at AS EndedAt,
                duration_minutes AS DurationMinutes,
                status AS Status,
                approved_by AS ApprovedBy;
            """;

        var completed = await connection.QuerySingleOrDefaultAsync<AuxiliaryWorkLog>(new CommandDefinition(
            updateSql,
            new
            {
                LogId = activeSession.Id,
                EndedAt = endedAt.UtcDateTime,
                DurationMinutes = durationMinutes,
                Status = status
            },
            transaction: transaction,
            cancellationToken: cancellationToken));

        if (completed is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new AuxiliaryOperationResult(null, "ALREADY_COMPLETED", "Активну сесію вже було завершено.");
        }

        await transaction.CommitAsync(cancellationToken);
        return new AuxiliaryOperationResult(completed, null, null);
    }

    public async Task<AuxiliaryWorkLog> RecordMicroTaskLogAsync(
        int shiftId,
        int employeeId,
        int taskId,
        DateTimeOffset occurredAt,
        decimal durationMinutes,
        string status,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            INSERT INTO auxiliary_work_logs (shift_id, employee_id, task_id, started_at, ended_at, duration_minutes, status)
            VALUES (@ShiftId, @EmployeeId, @TaskId, @OccurredAt, @OccurredAt, @DurationMinutes, @Status)
            RETURNING
                id AS Id,
                shift_id AS ShiftId,
                employee_id AS EmployeeId,
                task_id AS TaskId,
                started_at AS StartedAt,
                ended_at AS EndedAt,
                duration_minutes AS DurationMinutes,
                status AS Status,
                approved_by AS ApprovedBy;
            """;

        await using var connection = await OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleAsync<AuxiliaryWorkLog>(new CommandDefinition(
            sql,
            new
            {
                ShiftId = shiftId,
                EmployeeId = employeeId,
                TaskId = taskId,
                OccurredAt = occurredAt.UtcDateTime,
                DurationMinutes = durationMinutes,
                Status = status
            },
            cancellationToken: cancellationToken));
    }

    public async Task<AuxiliaryOperationResult> RecordMicroTaskAtomicAsync(
        int shiftId,
        int employeeId,
        AuxiliaryTask task,
        DateTimeOffset occurredAt,
        decimal standardShiftHours,
        IAuxiliaryTimeBoxPolicy timeBoxPolicy,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT id FROM employees WHERE id = @EmployeeId FOR UPDATE;",
            new { EmployeeId = employeeId },
            transaction: transaction,
            cancellationToken: cancellationToken));

        const string activeSql = """
            SELECT id
            FROM auxiliary_work_logs
            WHERE shift_id = @ShiftId
              AND employee_id = @EmployeeId
              AND status = 'in_progress'
            LIMIT 1;
            """;

        var activeId = await connection.ExecuteScalarAsync<long?>(new CommandDefinition(
            activeSql,
            new { ShiftId = shiftId, EmployeeId = employeeId },
            transaction: transaction,
            cancellationToken: cancellationToken));

        if (activeId.HasValue)
        {
            return new AuxiliaryOperationResult(
                null,
                "ACTIVE_AUX_SESSION",
                "Завершіть активну допоміжну сесію перед фіксацією мікрозадачі.");
        }

        const string usedMinutesSql = """
            SELECT COALESCE(SUM(duration_minutes), 0)::numeric
            FROM auxiliary_work_logs
            WHERE shift_id = @ShiftId
              AND employee_id = @EmployeeId
              AND status NOT IN ('rejected', 'in_progress');
            """;

        var existingMinutes = await connection.ExecuteScalarAsync<decimal>(new CommandDefinition(
            usedMinutesSql,
            new { ShiftId = shiftId, EmployeeId = employeeId },
            transaction: transaction,
            cancellationToken: cancellationToken));

        var status = EarnedHoursCalculator.DetermineAuxiliaryStatus(
            task,
            existingMinutes,
            task.FixedMinutes,
            standardShiftHours,
            timeBoxPolicy);

        const string insertSql = """
            INSERT INTO auxiliary_work_logs (shift_id, employee_id, task_id, started_at, ended_at, duration_minutes, status)
            VALUES (@ShiftId, @EmployeeId, @TaskId, @OccurredAt, @OccurredAt, @DurationMinutes, @Status)
            RETURNING
                id AS Id,
                shift_id AS ShiftId,
                employee_id AS EmployeeId,
                task_id AS TaskId,
                started_at AS StartedAt,
                ended_at AS EndedAt,
                duration_minutes AS DurationMinutes,
                status AS Status,
                approved_by AS ApprovedBy;
            """;

        var log = await connection.QuerySingleAsync<AuxiliaryWorkLog>(new CommandDefinition(
            insertSql,
            new
            {
                ShiftId = shiftId,
                EmployeeId = employeeId,
                TaskId = task.Id,
                OccurredAt = occurredAt.UtcDateTime,
                DurationMinutes = task.FixedMinutes,
                Status = status
            },
            transaction: transaction,
            cancellationToken: cancellationToken));

        await transaction.CommitAsync(cancellationToken);
        return new AuxiliaryOperationResult(log, null, null);
    }

    public async Task<AuxiliaryWorkLog?> UpdateAuxiliaryLogStatusAsync(
        long logId,
        string status,
        string approvedBy,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            UPDATE auxiliary_work_logs
            SET status = @Status,
                approved_by = @ApprovedBy
            WHERE id = @LogId
              AND status = 'pending_approval'
            RETURNING
                id AS Id,
                shift_id AS ShiftId,
                employee_id AS EmployeeId,
                task_id AS TaskId,
                started_at AS StartedAt,
                ended_at AS EndedAt,
                duration_minutes AS DurationMinutes,
                status AS Status,
                approved_by AS ApprovedBy;
            """;

        await using var connection = await OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<AuxiliaryWorkLog>(new CommandDefinition(
            sql,
            new
            {
                LogId = logId,
                Status = status,
                ApprovedBy = approvedBy.Trim()
            },
            cancellationToken: cancellationToken));
    }

    public async Task<IReadOnlyList<HourlyScanBucket>> GetShiftHourlyStatsAsync(
        int shiftId,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                date_trunc('hour', COALESCE(orig.scanned_at, se.scanned_at)) AS HourStart,
                GREATEST(0, COALESCE(SUM(CASE
                    WHEN se.event_type IN ('scan', 'rescan', 'partial_scan') THEN se.good_qty
                    WHEN se.event_type = 'reversal' THEN -se.good_qty
                    ELSE 0
                END), 0))::numeric AS GoodQty,
                GREATEST(0, COALESCE(SUM(CASE
                    WHEN se.event_type IN ('scan', 'rescan', 'partial_scan') THEN se.defect_qty
                    WHEN se.event_type = 'reversal' THEN -se.defect_qty
                    ELSE 0
                END), 0))::numeric AS DefectQty,
                GREATEST(0, COALESCE(SUM(CASE
                    WHEN se.event_type IN ('scan', 'rescan', 'partial_scan') THEN 1
                    WHEN se.event_type = 'reversal' THEN -1
                    ELSE 0
                END), 0))::int AS ScansCount
            FROM scan_events se
            LEFT JOIN scan_events orig ON orig.id = se.reversed_event_id
            WHERE se.shift_id = @ShiftId
              AND se.event_type IN ('scan', 'rescan', 'partial_scan', 'reversal')
            GROUP BY date_trunc('hour', COALESCE(orig.scanned_at, se.scanned_at))
            HAVING COALESCE(SUM(CASE
                WHEN se.event_type IN ('scan', 'rescan', 'partial_scan') THEN 1
                WHEN se.event_type = 'reversal' THEN -1
                ELSE 0
            END), 0) > 0
            ORDER BY HourStart;
            """;

        await using var connection = await OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<HourlyScanBucket>(new CommandDefinition(
            sql,
            new { ShiftId = shiftId },
            cancellationToken: cancellationToken));
        return rows.AsList();
    }

    private static string? MapQuantityErrorCode(string? policyErrorCode) =>
        policyErrorCode is "INVALID_DEFECT_QTY" or "DEFECT_QTY_EXCEEDS_AVAILABLE" or "INVALID_GOOD_QTY" or "QTY_EXCEEDS_AVAILABLE"
            ? "INVALID_QTY"
            : policyErrorCode;

    private sealed record ScanEventRow(
        long Id,
        int ShiftId,
        int EmployeeId,
        int OperationId,
        int PalletId,
        int OperationVersion,
        decimal GoodQty,
        decimal DefectQty,
        string EventType);

    private sealed record PalletHistoryEventRow(
        long Id,
        string EventType,
        decimal GoodQty,
        decimal DefectQty,
        int StepOrder,
        bool IsPacking,
        bool IsFinalSale);

    private sealed record LockedReworkRow(
        long Id,
        int PalletId,
        string PalletQrCode,
        long SourceScanEventId,
        int OperationId,
        string OperationCode,
        int OperationVersion,
        int SourceEmployeeId,
        decimal Qty,
        string? DefectReasonCode,
        string Status);

    private async Task<NpgsqlConnection> OpenConnectionAsync(CancellationToken cancellationToken)
    {
        var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        return connection;
    }

    private sealed class UtcDateTimeOffsetHandler : SqlMapper.TypeHandler<DateTimeOffset>
    {
        public override void SetValue(IDbDataParameter parameter, DateTimeOffset value)
        {
            parameter.Value = value.UtcDateTime;
        }

        public override DateTimeOffset Parse(object value)
        {
            return value switch
            {
                DateTimeOffset dateTimeOffset => dateTimeOffset,
                DateTime dateTime => new DateTimeOffset(DateTime.SpecifyKind(dateTime, DateTimeKind.Utc)),
                _ => throw new InvalidCastException($"Cannot convert {value.GetType()} to DateTimeOffset.")
            };
        }
    }
}
