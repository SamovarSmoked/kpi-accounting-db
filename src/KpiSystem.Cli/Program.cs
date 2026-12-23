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
        catch (Exception exception)
        {
            Log("ERR", ConsoleColor.Red, $"Не вдалося підключитись до PostgreSQL: {exception.Message}");
            return;
        }

        var warmedRows = _cache.GetBoardSnapshot().Sum(entry => entry.Value.Count);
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
        var commandTokens = input.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var commandName = commandTokens[0].ToLowerInvariant();

        switch (commandName)
        {
            case "exit":
            case "quit":
                Log("INFO", ConsoleColor.Cyan, "Завершення роботи консолі.");
                return true;

            case "help":
                PrintHelp();
                return false;

            case "add-worker":
                await HandleAddWorkerAsync(commandTokens);
                return false;

            case "add-op":
                await HandleAddOperationAsync(commandTokens);
                return false;

            case "scan":
                await HandleScanAsync(commandTokens);
                return false;

            case "board":
                await HandleBoardAsync(commandTokens);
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
                await HandleSetPriceAsync(commandTokens);
                return false;

            case "shift-next":
                await HandleShiftNextAsync();
                return false;

            default:
                Log("ERR", ConsoleColor.Red, $"Невідома команда '{commandTokens[0]}'. Введіть 'help'.");
                return false;
        }
    }

    private async Task HandleAddWorkerAsync(string[] commandTokens)
    {
        if (commandTokens.Length < 3)
        {
            Log("ERR", ConsoleColor.Red, "Формат: add-worker <бейдж> <ПІБ>");
            return;
        }

        var badge = commandTokens[1].Trim().ToUpperInvariant();
        var fullName = string.Join(' ', commandTokens.Skip(2));

        try
        {
            var activeShift = await _repository.GetActiveShiftAsync();
            var employee = await _repository.AddEmployeeAsync(badge, fullName, activeShift.Id);
            Log("EMP+", ConsoleColor.Green, $"Збережено в БД робітника #{employee.Id}: {employee.BadgeCode} — {employee.FullName}");
        }
        catch (PostgresException postgresException) when (postgresException.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            Log("ERR", ConsoleColor.Red, $"Робітник із бейджем {badge} вже існує в БД.");
        }
    }

    private async Task HandleAddOperationAsync(string[] commandTokens)
    {
        if (commandTokens.Length < 5)
        {
            Log("ERR", ConsoleColor.Red, "Формат: add-op <код> <норма/год> <вага_КПІ> <назва>");
            return;
        }

        var code = commandTokens[1].Trim().ToUpperInvariant();
        if (!TryParseDecimal(commandTokens[2], out var normPerHour) || normPerHour <= 0m)
        {
            Log("ERR", ConsoleColor.Red, "Невірна норма за годину.");
            return;
        }

        if (!TryParseDecimal(commandTokens[3], out var kpiWeight) || kpiWeight <= 0m)
        {
            Log("ERR", ConsoleColor.Red, "Невірний коефіцієнт КПІ.");
            return;
        }

        var name = string.Join(' ', commandTokens.Skip(4));

        try
        {
            var operation = await _repository.AddOperationAsync(code, name, normPerHour, kpiWeight);
            Log("OP+", ConsoleColor.Magenta, $"Додано в БД операцію #{operation.Id}: {operation.Code} ({operation.Name}) | норма {operation.NormPerHour}/год | вага {operation.KpiWeight}");
        }
        catch (PostgresException postgresException) when (postgresException.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            Log("ERR", ConsoleColor.Red, $"Операція {code} вже існує в БД.");
        }
    }

    private async Task HandleScanAsync(string[] commandTokens)
    {
        if (commandTokens.Length < 4)
        {
            Log("ERR", ConsoleColor.Red, "Формат: scan <бейдж> <код_операції> <QR_палети> [брак]");
            return;
        }

        var badge = commandTokens[1].Trim().ToUpperInvariant();
        var operationCode = commandTokens[2].Trim().ToUpperInvariant();
        var palletQr = commandTokens[3].Trim().ToUpperInvariant();
        var defectQty = 0m;

        if (commandTokens.Length >= 5 && (!TryParseDecimal(commandTokens[4], out defectQty) || defectQty < 0m))
        {
            Log("ERR", ConsoleColor.Red, "Невірна кількість браку.");
            return;
        }

        var outcome = await _engine.RecordPalletScanAsync(badge, operationCode, palletQr, defectQty);
        if (!outcome.Success)
        {
            Log("ERR", ConsoleColor.Red, $"[{outcome.ErrorCode}] {outcome.ErrorMessage}");
            return;
        }

        var stats = outcome.UpdatedStats!;
        var kpi = outcome.Kpi!;
        Log("SCAN", ConsoleColor.Cyan, $"{badge} -> {operationCode} | палета {palletQr} (брак {defectQty}) | палет у зміні: {stats.PalletsCount}");
        Log("KPI", ConsoleColor.Yellow, $"{badge}/{operationCode}: всього {stats.GoodQty} шт. (брак {stats.DefectQty}) | темп {kpi.ExecutionRate:P0} | якість {kpi.QualityFactor:P0} | KPI = {kpi.Score}");

        if (outcome.Sale is { } sale)
        {
            Log("SALE", ConsoleColor.Green, $"ПРОДАНО палету #{sale.PalletId}: {sale.SoldQty} шт. | Виручка ${sale.Revenue:F2} | Прибуток ${sale.Profit:F2}");
        }
    }

    private async Task HandleBoardAsync(string[] commandTokens)
    {
        var shift = await _repository.GetActiveShiftAsync();
        var employees = (await _repository.GetEmployeesAsync()).ToDictionary(employee => employee.Id);
        var operations = (await _repository.GetOperationsAsync()).ToDictionary(operation => operation.Id);
        var hoursWorked = EarnedHoursCalculator.CalculateElapsedShiftHours(shift.StartedAt, DateTimeOffset.UtcNow);

        if (commandTokens.Length >= 2)
        {
            var badge = commandTokens[1].Trim().ToUpperInvariant();
            var employee = await _repository.GetEmployeeByBadgeAsync(badge);
            if (employee is null)
            {
                Log("ERR", ConsoleColor.Red, $"Робітника {badge} не знайдено.");
                return;
            }

            PrintEmployeeStats(employee, _cache.GetEmployeeStats(employee.Id), operations, hoursWorked);
            return;
        }

        var snapshot = _cache.GetBoardSnapshot();
        Log("INFO", ConsoleColor.Cyan, $"Зріз хеш-таблиці для зміни #{shift.Id} ({shift.Name}):");
        if (snapshot.Count == 0)
        {
            Console.WriteLine("  (поки що немає жодного скану в цій зміні)");
            return;
        }

        foreach (var entry in snapshot.OrderBy(entry => entry.Key))
        {
            if (employees.TryGetValue(entry.Key, out var employee))
            {
                PrintEmployeeStats(employee, entry.Value, operations, hoursWorked);
            }
        }
    }

    private static void PrintEmployeeStats(
        Employee employee,
        IReadOnlyDictionary<int, OperationStats> statsByOperation,
        IReadOnlyDictionary<int, Operation> operations,
        decimal hoursWorked)
    {
        Console.WriteLine($"  [{employee.BadgeCode}] {employee.FullName}:");
        if (statsByOperation.Count == 0)
        {
            Console.WriteLine("    - немає даних");
            return;
        }

        foreach (var operationEntry in statsByOperation.OrderBy(operationEntry => operationEntry.Key))
        {
            if (operations.TryGetValue(operationEntry.Key, out var operation))
            {
                var kpi = KpiCalculator.Calculate(operationEntry.Value, operation, hoursWorked);
                Console.WriteLine($"    - {operation.Code,-10} ({operation.Name}): good={operationEntry.Value.GoodQty}, defect={operationEntry.Value.DefectQty}, pallets={operationEntry.Value.PalletsCount}, KPI={kpi.Score}");
            }
        }
    }

    private async Task HandleWorkersAsync()
    {
        var employees = await _repository.GetEmployeesAsync();
        Log("INFO", ConsoleColor.Cyan, $"Робітники ({employees.Count}):");
        foreach (var employee in employees)
        {
            Console.WriteLine($"  #{employee.Id,-2} {employee.BadgeCode,-8} {employee.FullName,-24} | зміна #{employee.DefaultShiftId} | {employee.RoleTitle}");
        }
    }

    private async Task HandleOperationsAsync()
    {
        var operations = await _repository.GetOperationsAsync();
        Log("INFO", ConsoleColor.Cyan, $"Операції ({operations.Count}):");
        foreach (var operation in operations)
        {
            Console.WriteLine($"  #{operation.Id,-2} {operation.Code,-10} {operation.Name,-30} | норма={operation.NormPerHour}/год | вага={operation.KpiWeight}");
        }
    }

    private async Task HandlePalletsAsync()
    {
        var pallets = await _repository.GetPalletsAsync();
        Log("INFO", ConsoleColor.Cyan, $"Палети ({pallets.Count}):");
        foreach (var pallet in pallets)
        {
            Console.WriteLine($"  #{pallet.Id,-2} {pallet.QrCode,-14} product=#{pallet.ProductId} | qty={pallet.PlannedQty,-5} | status={pallet.Status}");
        }
    }

    private async Task HandleProductsAsync()
    {
        var products = await _repository.GetProductsAsync();
        Log("INFO", ConsoleColor.Cyan, $"Продукти ({products.Count}):");
        foreach (var product in products)
        {
            Console.WriteLine($"  #{product.Id,-2} {product.Sku,-12} {product.Name,-24} | cost=${product.UnitCost:F2} | price=${product.SalePrice:F2}");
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

    private async Task HandleSetPriceAsync(string[] commandTokens)
    {
        if (commandTokens.Length < 3 || !TryParseDecimal(commandTokens[2], out var newPrice) || newPrice < 0m)
        {
            Log("ERR", ConsoleColor.Red, "Формат: set-price <SKU> <ціна>");
            return;
        }

        var updatedProduct = await _repository.UpdateProductPriceAsync(commandTokens[1], newPrice);
        if (updatedProduct is null)
        {
            Log("ERR", ConsoleColor.Red, $"Продукт {commandTokens[1]} не знайдено.");
            return;
        }

        Log("INFO", ConsoleColor.Cyan, $"Оновлено ціну {updatedProduct.Sku} ({updatedProduct.Name}): ${updatedProduct.SalePrice:F2}");
    }

    private async Task HandleShiftNextAsync()
    {
        var nextShift = await _engine.SwitchToNextShiftAsync();
        Log("SHIFT", ConsoleColor.Blue, $"Перемкнуто на зміну #{nextShift.Id}: {nextShift.Name}. Хеш-таблицю в RAM очищено.");
    }

    private static bool TryParseDecimal(string rawValue, out decimal value)
    {
        var normalized = rawValue.Trim().Replace(',', '.');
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
