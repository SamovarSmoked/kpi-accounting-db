using System.Data;
using Dapper;
using KpiSystem.Domain;
using Npgsql;

namespace KpiSystem.Storage;

public interface IKpiRepository
{
    Task<Shift> GetActiveShiftAsync(CancellationToken ct = default);
    Task<Shift> SwitchToNextShiftAsync(CancellationToken ct = default);
    Task<IReadOnlyList<Employee>> GetEmployeesAsync(CancellationToken ct = default);
    Task<Employee?> GetEmployeeByBadgeAsync(string badgeCode, CancellationToken ct = default);
    Task<Employee> AddEmployeeAsync(string badgeCode, string fullName, int? defaultShiftId, string roleTitle = "Оператор", CancellationToken ct = default);
    Task<IReadOnlyList<Operation>> GetOperationsAsync(CancellationToken ct = default);
    Task<Operation?> GetOperationByCodeAsync(string code, CancellationToken ct = default);
    Task<Operation> AddOperationAsync(string code, string name, decimal normPerHour, decimal kpiWeight, bool isPacking = false, bool isFinalSale = false, CancellationToken ct = default);
    Task<IReadOnlyList<Pallet>> GetPalletsAsync(CancellationToken ct = default);
    Task<Pallet?> GetPalletByQrAsync(string qrCode, CancellationToken ct = default);
    Task<IReadOnlyList<Product>> GetProductsAsync(CancellationToken ct = default);
    Task<Product?> UpdateProductPriceAsync(string sku, decimal newSalePrice, CancellationToken ct = default);
    Task<IReadOnlyList<ShiftBoardRow>> GetShiftAggregatesAsync(int shiftId, CancellationToken ct = default);
    Task<long> InsertScanEventAsync(int shiftId, int employeeId, int operationId, int palletId, decimal goodQty, decimal defectQty, DateTimeOffset scannedAt, CancellationToken ct = default);
    Task<SaleEntry?> GetSaleByScanEventIdAsync(long scanEventId, CancellationToken ct = default);
    Task<SalesSummary> GetSalesSummaryAsync(int? shiftId = null, CancellationToken ct = default);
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

    public async Task<Shift> GetActiveShiftAsync(CancellationToken ct = default)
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

        await using var conn = await OpenConnectionAsync(ct);
        var shift = await conn.QuerySingleOrDefaultAsync<Shift>(new CommandDefinition(sql, cancellationToken: ct));
        return shift ?? throw new InvalidOperationException("No active shift found in database.");
    }

    public async Task<Shift> SwitchToNextShiftAsync(CancellationToken ct = default)
    {
        await using var conn = await OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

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

        var current = await conn.QuerySingleOrDefaultAsync<Shift>(new CommandDefinition(currentSql, transaction: tx, cancellationToken: ct))
            ?? throw new InvalidOperationException("No active shift found to close.");

        const string closeSql = """
            UPDATE shifts
            SET is_active = FALSE,
                ended_at = NOW()
            WHERE id = @Id;
            """;

        await conn.ExecuteAsync(new CommandDefinition(closeSql, new { current.Id }, transaction: tx, cancellationToken: ct));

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

        var nextExisting = await conn.QuerySingleOrDefaultAsync<Shift>(
            new CommandDefinition(nextExistingSql, new { CurrentOrder = current.ShiftOrder }, transaction: tx, cancellationToken: ct));

        Shift activated;
        if (nextExisting is not null)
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

            activated = await conn.QuerySingleAsync<Shift>(
                new CommandDefinition(activateSql, new { nextExisting.Id }, transaction: tx, cancellationToken: ct));
        }
        else
        {
            var nextOrder = current.ShiftOrder + 1;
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

            activated = await conn.QuerySingleAsync<Shift>(
                new CommandDefinition(insertShiftSql, new { ShiftOrder = nextOrder, Name = $"Зміна {nextOrder}" }, transaction: tx, cancellationToken: ct));
        }

        await tx.CommitAsync(ct);
        return activated;
    }

    public async Task<IReadOnlyList<Employee>> GetEmployeesAsync(CancellationToken ct = default)
    {
        const string sql = """
            SELECT
                id AS Id,
                full_name AS FullName,
                badge_code AS BadgeCode,
                default_shift_id AS DefaultShiftId,
                role_title AS RoleTitle,
                is_active AS IsActive
            FROM employees
            ORDER BY id;
            """;

        await using var conn = await OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync<Employee>(new CommandDefinition(sql, cancellationToken: ct));
        return rows.AsList();
    }

    public async Task<Employee?> GetEmployeeByBadgeAsync(string badgeCode, CancellationToken ct = default)
    {
        const string sql = """
            SELECT
                id AS Id,
                full_name AS FullName,
                badge_code AS BadgeCode,
                default_shift_id AS DefaultShiftId,
                role_title AS RoleTitle,
                is_active AS IsActive
            FROM employees
            WHERE UPPER(badge_code) = UPPER(@BadgeCode)
            LIMIT 1;
            """;

        await using var conn = await OpenConnectionAsync(ct);
        return await conn.QuerySingleOrDefaultAsync<Employee>(
            new CommandDefinition(sql, new { BadgeCode = badgeCode.Trim() }, cancellationToken: ct));
    }

    public async Task<Employee> AddEmployeeAsync(
        string badgeCode,
        string fullName,
        int? defaultShiftId,
        string roleTitle = "Оператор",
        CancellationToken ct = default)
    {
        const string sql = """
            INSERT INTO employees (full_name, badge_code, default_shift_id, role_title)
            VALUES (@FullName, UPPER(@BadgeCode), @DefaultShiftId, @RoleTitle)
            RETURNING
                id AS Id,
                full_name AS FullName,
                badge_code AS BadgeCode,
                default_shift_id AS DefaultShiftId,
                role_title AS RoleTitle,
                is_active AS IsActive;
            """;

        await using var conn = await OpenConnectionAsync(ct);
        return await conn.QuerySingleAsync<Employee>(new CommandDefinition(
            sql,
            new
            {
                FullName = fullName.Trim(),
                BadgeCode = badgeCode.Trim(),
                DefaultShiftId = defaultShiftId,
                RoleTitle = roleTitle
            },
            cancellationToken: ct));
    }

    public async Task<IReadOnlyList<Operation>> GetOperationsAsync(CancellationToken ct = default)
    {
        const string sql = """
            SELECT
                id AS Id,
                code AS Code,
                name AS Name,
                sequence_order AS SequenceOrder,
                norm_per_hour AS NormPerHour,
                kpi_weight AS KpiWeight,
                is_packing AS IsPacking,
                is_final_sale AS IsFinalSale,
                version AS Version,
                is_active AS IsActive
            FROM operations
            ORDER BY sequence_order, id;
            """;

        await using var conn = await OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync<Operation>(new CommandDefinition(sql, cancellationToken: ct));
        return rows.AsList();
    }

    public async Task<Operation?> GetOperationByCodeAsync(string code, CancellationToken ct = default)
    {
        const string sql = """
            SELECT
                id AS Id,
                code AS Code,
                name AS Name,
                sequence_order AS SequenceOrder,
                norm_per_hour AS NormPerHour,
                kpi_weight AS KpiWeight,
                is_packing AS IsPacking,
                is_final_sale AS IsFinalSale,
                version AS Version,
                is_active AS IsActive
            FROM operations
            WHERE UPPER(code) = UPPER(@Code)
            LIMIT 1;
            """;

        await using var conn = await OpenConnectionAsync(ct);
        return await conn.QuerySingleOrDefaultAsync<Operation>(
            new CommandDefinition(sql, new { Code = code.Trim() }, cancellationToken: ct));
    }

    public async Task<Operation> AddOperationAsync(
        string code,
        string name,
        decimal normPerHour,
        decimal kpiWeight,
        bool isPacking = false,
        bool isFinalSale = false,
        CancellationToken ct = default)
    {
        const string sql = """
            INSERT INTO operations (code, name, sequence_order, norm_per_hour, kpi_weight, is_packing, is_final_sale)
            VALUES (
                UPPER(@Code),
                @Name,
                (SELECT COALESCE(MAX(sequence_order), 0) + 1 FROM operations),
                @NormPerHour,
                @KpiWeight,
                @IsPacking,
                @IsFinalSale
            )
            RETURNING
                id AS Id,
                code AS Code,
                name AS Name,
                sequence_order AS SequenceOrder,
                norm_per_hour AS NormPerHour,
                kpi_weight AS KpiWeight,
                is_packing AS IsPacking,
                is_final_sale AS IsFinalSale,
                version AS Version,
                is_active AS IsActive;
            """;

        await using var conn = await OpenConnectionAsync(ct);
        return await conn.QuerySingleAsync<Operation>(new CommandDefinition(
            sql,
            new
            {
                Code = code.Trim(),
                Name = name.Trim(),
                NormPerHour = normPerHour,
                KpiWeight = kpiWeight,
                IsPacking = isPacking,
                IsFinalSale = isFinalSale
            },
            cancellationToken: ct));
    }

    public async Task<IReadOnlyList<Pallet>> GetPalletsAsync(CancellationToken ct = default)
    {
        const string sql = """
            SELECT
                id AS Id,
                qr_code AS QrCode,
                product_id AS ProductId,
                planned_qty AS PlannedQty,
                status AS Status
            FROM pallets
            ORDER BY id;
            """;

        await using var conn = await OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync<Pallet>(new CommandDefinition(sql, cancellationToken: ct));
        return rows.AsList();
    }

    public async Task<Pallet?> GetPalletByQrAsync(string qrCode, CancellationToken ct = default)
    {
        const string sql = """
            SELECT
                id AS Id,
                qr_code AS QrCode,
                product_id AS ProductId,
                planned_qty AS PlannedQty,
                status AS Status
            FROM pallets
            WHERE UPPER(qr_code) = UPPER(@QrCode)
            LIMIT 1;
            """;

        await using var conn = await OpenConnectionAsync(ct);
        return await conn.QuerySingleOrDefaultAsync<Pallet>(
            new CommandDefinition(sql, new { QrCode = qrCode.Trim() }, cancellationToken: ct));
    }

    public async Task<IReadOnlyList<Product>> GetProductsAsync(CancellationToken ct = default)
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

        await using var conn = await OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync<Product>(new CommandDefinition(sql, cancellationToken: ct));
        return rows.AsList();
    }

    public async Task<Product?> UpdateProductPriceAsync(string sku, decimal newSalePrice, CancellationToken ct = default)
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

        await using var conn = await OpenConnectionAsync(ct);
        return await conn.QuerySingleOrDefaultAsync<Product>(
            new CommandDefinition(sql, new { Sku = sku.Trim(), NewSalePrice = newSalePrice }, cancellationToken: ct));
    }

    public async Task<IReadOnlyList<ShiftBoardRow>> GetShiftAggregatesAsync(int shiftId, CancellationToken ct = default)
    {
        const string sql = """
            SELECT
                employee_id AS EmployeeId,
                operation_id AS OperationId,
                COALESCE(SUM(good_qty), 0)::numeric AS GoodQty,
                COALESCE(SUM(defect_qty), 0)::numeric AS DefectQty,
                COUNT(*)::int AS PalletsCount,
                MAX(scanned_at) AS LastScanAt
            FROM scan_events
            WHERE shift_id = @ShiftId
            GROUP BY employee_id, operation_id;
            """;

        await using var conn = await OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync<ShiftBoardRow>(
            new CommandDefinition(sql, new { ShiftId = shiftId }, cancellationToken: ct));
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
        CancellationToken ct = default)
    {
        const string sql = """
            INSERT INTO scan_events (shift_id, employee_id, operation_id, pallet_id, good_qty, defect_qty, event_type, scanned_at)
            VALUES (@ShiftId, @EmployeeId, @OperationId, @PalletId, @GoodQty, @DefectQty, 'scan', @ScannedAt)
            RETURNING id;
            """;

        await using var conn = await OpenConnectionAsync(ct);
        return await conn.ExecuteScalarAsync<long>(new CommandDefinition(
            sql,
            new
            {
                ShiftId = shiftId,
                EmployeeId = employeeId,
                OperationId = operationId,
                PalletId = palletId,
                GoodQty = goodQty,
                DefectQty = defectQty,
                ScannedAt = scannedAt.UtcDateTime
            },
            cancellationToken: ct));
    }

    public async Task<SaleEntry?> GetSaleByScanEventIdAsync(long scanEventId, CancellationToken ct = default)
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

        await using var conn = await OpenConnectionAsync(ct);
        return await conn.QuerySingleOrDefaultAsync<SaleEntry>(
            new CommandDefinition(sql, new { ScanEventId = scanEventId }, cancellationToken: ct));
    }

    public async Task<SalesSummary> GetSalesSummaryAsync(int? shiftId = null, CancellationToken ct = default)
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

        await using var conn = await OpenConnectionAsync(ct);
        return await conn.QuerySingleAsync<SalesSummary>(
            new CommandDefinition(sql, new { ShiftId = shiftId }, cancellationToken: ct));
    }

    private async Task<NpgsqlConnection> OpenConnectionAsync(CancellationToken ct)
    {
        var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync(ct);
        return conn;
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
                DateTimeOffset dto => dto,
                DateTime dt => new DateTimeOffset(DateTime.SpecifyKind(dt, DateTimeKind.Utc)),
                _ => throw new InvalidCastException($"Cannot convert {value.GetType()} to DateTimeOffset.")
            };
        }
    }
}
