using System.Globalization;
using System.Text;
using KpiSystem.Domain;
using KpiSystem.Storage;
using Npgsql;

Console.OutputEncoding = Encoding.UTF8;
Console.InputEncoding = Encoding.UTF8;

var connectionString = Environment.GetEnvironmentVariable("KPI_DB_CONNECTION")
    ?? "Host=localhost;Port=5432;Database=kpi_system;Username=kpi_user;Password=kpi_password";

var repository = new PostgresKpiRepository(connectionString);
var cache = new ShiftBoardCache(1);
var engine = new KpiEngineService(repository, cache);

var cli = new KpiPostgresCli(repository, cache, engine);
await cli.RunAsync();

internal sealed class KpiPostgresCli
{
    private readonly IKpiRepository _repository;
    private readonly IShiftBoardCache _cache;
    private readonly KpiEngineService _engine;

    public KpiPostgresCli(IKpiRepository repository, IShiftBoardCache cache, KpiEngineService engine)
    {
        _repository = repository;
        _cache = cache;
        _engine = engine;
    }

    public async Task RunAsync()
    {
        Shift activeShift;
        try
        {
            activeShift = await _engine.WarmUpAsync();
        }
        catch (Exception ex)
        {
            Log("ERR", ConsoleColor.Red, $"Не вдалося підключитись до PostgreSQL: {ex.Message}");
            return;
        }

        var warmedRows = _cache.GetBoardSnapshot().Sum(e => e.Value.Count);
        Log("INFO", ConsoleColor.Cyan, $"Підключено до PostgreSQL. Прогріто записів у хеш-таблиці: {warmedRows}.");
        Log("SHIFT", ConsoleColor.Blue, $"Активна зміна #{activeShift.Id}: {activeShift.Name}");
        PrintHelp();

        while (true)
        {
            Console.Write("> ");
            var line = Console.ReadLine();
            if (line is null)
            {
                break;
            }

            var trimmed = line.Trim();
            if (trimmed.Length == 0)
            {
                continue;
            }

            if (await HandleCommandAsync(trimmed))
            {
                break;
            }
        }
    }

    private async Task<bool> HandleCommandAsync(string input)
    {
        var parts = input.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var cmd = parts[0].ToLowerInvariant();

        switch (cmd)
        {
            case "exit":
            case "quit":
                Log("INFO", ConsoleColor.Cyan, "Завершення роботи консолі.");
                return true;

            case "help":
                PrintHelp();
                return false;

            case "add-worker":
                await HandleAddWorkerAsync(parts);
                return false;

            case "add-op":
                await HandleAddOperationAsync(parts);
                return false;

            case "scan":
                await HandleScanAsync(parts);
                return false;

            case "board":
                await HandleBoardAsync(parts);
                return false;

            case "workers":
                await HandleWorkersAsync();
                return false;

            case "ops":
                await HandleOperationsAsync();
                return false;

            case "pallets":
                await HandlePalletsAsync();
                return false;

            case "products":
                await HandleProductsAsync();
                return false;

            case "sales":
                await HandleSalesAsync();
                return false;

            case "set-price":
                await HandleSetPriceAsync(parts);
                return false;

            case "shift-next":
                await HandleShiftNextAsync();
                return false;

            default:
                Log("ERR", ConsoleColor.Red, $"Невідома команда '{parts[0]}'. Введіть 'help'.");
                return false;
        }
    }

    private async Task HandleAddWorkerAsync(string[] parts)
    {
        if (parts.Length < 3)
        {
            Log("ERR", ConsoleColor.Red, "Формат: add-worker <бейдж> <ПІБ>");
            return;
        }

        var badge = parts[1].Trim().ToUpperInvariant();
        var fullName = string.Join(' ', parts.Skip(2));

        try
        {
            var activeShift = await _repository.GetActiveShiftAsync();
            var employee = await _repository.AddEmployeeAsync(badge, fullName, activeShift.Id);
            Log("EMP+", ConsoleColor.Green, $"Збережено в БД робітника #{employee.Id}: {employee.BadgeCode} — {employee.FullName}");
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            Log("ERR", ConsoleColor.Red, $"Робітник із бейджем {badge} вже існує в БД.");
        }
    }

    private async Task HandleAddOperationAsync(string[] parts)
    {
        if (parts.Length < 5)
        {
            Log("ERR", ConsoleColor.Red, "Формат: add-op <код> <норма/год> <вага_КПІ> <назва>");
            return;
        }

        var code = parts[1].Trim().ToUpperInvariant();
        if (!TryParseDecimal(parts[2], out var normPerHour) || normPerHour <= 0m)
        {
            Log("ERR", ConsoleColor.Red, "Невірна норма за годину.");
            return;
        }

        if (!TryParseDecimal(parts[3], out var kpiWeight) || kpiWeight <= 0m)
        {
            Log("ERR", ConsoleColor.Red, "Невірний коефіцієнт КПІ.");
            return;
        }

        var name = string.Join(' ', parts.Skip(4));

        try
        {
            var op = await _repository.AddOperationAsync(code, name, normPerHour, kpiWeight);
            Log("OP+", ConsoleColor.Magenta, $"Додано в БД операцію #{op.Id}: {op.Code} ({op.Name}) | норма {op.NormPerHour}/год | вага {op.KpiWeight}");
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            Log("ERR", ConsoleColor.Red, $"Операція {code} вже існує в БД.");
        }
    }

    private async Task HandleScanAsync(string[] parts)
    {
        if (parts.Length < 4)
        {
            Log("ERR", ConsoleColor.Red, "Формат: scan <бейдж> <код_операції> <QR_палети> [брак]");
            return;
        }

        var badge = parts[1].Trim().ToUpperInvariant();
        var opCode = parts[2].Trim().ToUpperInvariant();
        var palletQr = parts[3].Trim().ToUpperInvariant();
        var defectQty = 0m;

        if (parts.Length >= 5 && (!TryParseDecimal(parts[4], out defectQty) || defectQty < 0m))
        {
            Log("ERR", ConsoleColor.Red, "Невірна кількість браку.");
            return;
        }

        var outcome = await _engine.RecordPalletScanAsync(badge, opCode, palletQr, defectQty);
        if (!outcome.Success)
        {
            Log("ERR", ConsoleColor.Red, $"[{outcome.ErrorCode}] {outcome.ErrorMessage}");
            return;
        }

        var stats = outcome.UpdatedStats!;
        var kpi = outcome.Kpi!;
        Log("SCAN", ConsoleColor.Cyan, $"{badge} -> {opCode} | палета {palletQr} (брак {defectQty}) | палет у зміні: {stats.PalletsCount}");
        Log("KPI", ConsoleColor.Yellow, $"{badge}/{opCode}: всього {stats.GoodQty} шт. (брак {stats.DefectQty}) | темп {kpi.ExecutionRate:P0} | якість {kpi.QualityFactor:P0} | KPI = {kpi.Score}");

        if (outcome.Sale is { } sale)
        {
            Log("SALE", ConsoleColor.Green, $"ПРОДАНО палету #{sale.PalletId}: {sale.SoldQty} шт. | Виручка ${sale.Revenue:F2} | Прибуток ${sale.Profit:F2}");
        }
    }

    private async Task HandleBoardAsync(string[] parts)
    {
        var shift = await _repository.GetActiveShiftAsync();
        var employees = (await _repository.GetEmployeesAsync()).ToDictionary(e => e.Id);
        var operations = (await _repository.GetOperationsAsync()).ToDictionary(o => o.Id);
        var hoursWorked = Math.Max(1m, (decimal)(DateTimeOffset.UtcNow - shift.StartedAt).TotalHours);

        if (parts.Length >= 2)
        {
            var badge = parts[1].Trim().ToUpperInvariant();
            var emp = await _repository.GetEmployeeByBadgeAsync(badge);
            if (emp is null)
            {
                Log("ERR", ConsoleColor.Red, $"Робітника {badge} не знайдено.");
                return;
            }

            PrintEmployeeStats(emp, _cache.GetEmployeeStats(emp.Id), operations, hoursWorked);
            return;
        }

        var snapshot = _cache.GetBoardSnapshot();
        Log("INFO", ConsoleColor.Cyan, $"Зріз хеш-таблиці для зміни #{shift.Id} ({shift.Name}):");
        if (snapshot.Count == 0)
        {
            Console.WriteLine("  (поки що немає жодного скану в цій зміні)");
            return;
        }

        foreach (var entry in snapshot.OrderBy(e => e.Key))
        {
            if (employees.TryGetValue(entry.Key, out var emp))
            {
                PrintEmployeeStats(emp, entry.Value, operations, hoursWorked);
            }
        }
    }

    private static void PrintEmployeeStats(
        Employee emp,
        IReadOnlyDictionary<int, OperationStats> statsByOperation,
        IReadOnlyDictionary<int, Operation> operations,
        decimal hoursWorked)
    {
        Console.WriteLine($"  [{emp.BadgeCode}] {emp.FullName}:");
        if (statsByOperation.Count == 0)
        {
            Console.WriteLine("    - немає даних");
            return;
        }

        foreach (var opEntry in statsByOperation.OrderBy(e => e.Key))
        {
            if (operations.TryGetValue(opEntry.Key, out var op))
            {
                var kpi = KpiCalculator.Calculate(opEntry.Value, op, hoursWorked);
                Console.WriteLine($"    - {op.Code,-10} ({op.Name}): good={opEntry.Value.GoodQty}, defect={opEntry.Value.DefectQty}, pallets={opEntry.Value.PalletsCount}, KPI={kpi.Score}");
            }
        }
    }

    private async Task HandleWorkersAsync()
    {
        var workers = await _repository.GetEmployeesAsync();
        Log("INFO", ConsoleColor.Cyan, $"Робітники ({workers.Count}):");
        foreach (var w in workers)
        {
            Console.WriteLine($"  #{w.Id,-2} {w.BadgeCode,-8} {w.FullName,-24} | зміна #{w.DefaultShiftId} | {w.RoleTitle}");
        }
    }

    private async Task HandleOperationsAsync()
    {
        var ops = await _repository.GetOperationsAsync();
        Log("INFO", ConsoleColor.Cyan, $"Операції ({ops.Count}):");
        foreach (var op in ops)
        {
            Console.WriteLine($"  #{op.Id,-2} {op.Code,-10} {op.Name,-30} | норма={op.NormPerHour}/год | вага={op.KpiWeight}");
        }
    }

    private async Task HandlePalletsAsync()
    {
        var pallets = await _repository.GetPalletsAsync();
        Log("INFO", ConsoleColor.Cyan, $"Палети ({pallets.Count}):");
        foreach (var p in pallets)
        {
            Console.WriteLine($"  #{p.Id,-2} {p.QrCode,-14} product=#{p.ProductId} | qty={p.PlannedQty,-5} | status={p.Status}");
        }
    }

    private async Task HandleProductsAsync()
    {
        var products = await _repository.GetProductsAsync();
        Log("INFO", ConsoleColor.Cyan, $"Продукти ({products.Count}):");
        foreach (var pr in products)
        {
            Console.WriteLine($"  #{pr.Id,-2} {pr.Sku,-12} {pr.Name,-24} | cost=${pr.UnitCost:F2} | price=${pr.SalePrice:F2}");
        }
    }

    private async Task HandleSalesAsync()
    {
        var activeShift = await _repository.GetActiveShiftAsync();
        var shiftSales = await _repository.GetSalesSummaryAsync(activeShift.Id);
        var totalSales = await _repository.GetSalesSummaryAsync();

        Log("SALE", ConsoleColor.Green, $"Зміна #{activeShift.Id}: палет={shiftSales.SoldPallets}, продано={shiftSales.TotalUnitsSold} шт., виручка=${shiftSales.TotalRevenue:F2}, прибуток=${shiftSales.TotalProfit:F2}");
        Log("SALE", ConsoleColor.Green, $"Загалом:   палет={totalSales.SoldPallets}, продано={totalSales.TotalUnitsSold} шт., виручка=${totalSales.TotalRevenue:F2}, прибуток=${totalSales.TotalProfit:F2}");
    }

    private async Task HandleSetPriceAsync(string[] parts)
    {
        if (parts.Length < 3 || !TryParseDecimal(parts[2], out var newPrice) || newPrice < 0m)
        {
            Log("ERR", ConsoleColor.Red, "Формат: set-price <SKU> <ціна>");
            return;
        }

        var updated = await _repository.UpdateProductPriceAsync(parts[1], newPrice);
        if (updated is null)
        {
            Log("ERR", ConsoleColor.Red, $"Продукт {parts[1]} не знайдено.");
            return;
        }

        Log("INFO", ConsoleColor.Cyan, $"Оновлено ціну {updated.Sku} ({updated.Name}): ${updated.SalePrice:F2}");
    }

    private async Task HandleShiftNextAsync()
    {
        var next = await _engine.SwitchToNextShiftAsync();
        Log("SHIFT", ConsoleColor.Blue, $"Перемкнуто на зміну #{next.Id}: {next.Name}. Хеш-таблицю в RAM очищено.");
    }

    private static bool TryParseDecimal(string raw, out decimal value)
    {
        var normalized = raw.Trim().Replace(',', '.');
        return decimal.TryParse(normalized, NumberStyles.Number, CultureInfo.InvariantCulture, out value);
    }

    private static void PrintHelp()
    {
        Console.WriteLine("Команди:");
        Console.WriteLine("  add-worker <бейдж> <ПІБ>                     - додати робітника в БД на льоту");
        Console.WriteLine("  add-op <код> <норма/год> <вага_КПІ> <назва>  - додати операцію в БД на льоту");
        Console.WriteLine("  scan <бейдж> <опер> <QR_палети> [брак]       - провести QR-палету (Postgres + RAM)");
        Console.WriteLine("  board [бейдж]                                - зріз хеш-таблиці та KPI");
        Console.WriteLine("  workers | ops | pallets | products           - довідники з БД");
        Console.WriteLine("  sales | set-price <SKU> <ціна>               - продажі, заробіток і прайс");
        Console.WriteLine("  shift-next                                   - перемкнути зміну по порядку");
        Console.WriteLine("  help | exit                                  - довідка / вихід");
    }

    private static void Log(string tag, ConsoleColor color, string message)
    {
        var timestamp = DateTimeOffset.Now.ToString("HH:mm:ss");
        Console.Write($"[{timestamp}] ");
        var previousColor = Console.ForegroundColor;
        Console.ForegroundColor = color;
        Console.Write($"[{tag}]");
        Console.ForegroundColor = previousColor;
        Console.WriteLine($" {message}");
    }
}
