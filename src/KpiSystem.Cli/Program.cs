using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using KpiSystem.Domain;
using KpiSystem.Storage;

Console.OutputEncoding = Encoding.UTF8;
Console.InputEncoding = Encoding.UTF8;

var runtime = new KpiConsoleRuntime();
runtime.Run();

internal sealed class KpiConsoleRuntime
{
    private readonly ShiftBoardCache _cache = new(1);
    private readonly ConcurrentDictionary<string, Employee> _employeesByBadge = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<int, Employee> _employeesById = new();
    private readonly ConcurrentDictionary<string, Operation> _operationsByCode = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<int, Operation> _operationsById = new();
    private readonly List<Shift> _shifts = [];
    private int _nextEmployeeId = 1;
    private int _nextOperationId = 1;
    private int _activeShiftIndex;

    public KpiConsoleRuntime()
    {
        SeedInitialData();
    }

    public void Run()
    {
        Log("INFO", ConsoleColor.Cyan, "KPI System Live Console запущено (режим in-memory MVP).");
        Log("SHIFT", ConsoleColor.Blue, $"Активна зміна #{CurrentShift.Id}: {CurrentShift.Name}");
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

            if (HandleCommand(trimmed))
            {
                break;
            }
        }
    }

    private Shift CurrentShift => _shifts[_activeShiftIndex];

    private void SeedInitialData()
    {
        var now = DateTimeOffset.UtcNow;
        _shifts.Add(new Shift(1, 1, "Зміна 1 (Денна 08:00-16:00)", now, null, true));
        _shifts.Add(new Shift(2, 2, "Зміна 2 (Вечірня 16:00-00:00)", now.AddHours(8), null, false));

        AddOperationInternal("OP-PCB", 20m, 1.30m, "Монтаж плати (SMT)");
        AddOperationInternal("OP-COOL", 25m, 1.15m, "Збірка охолодження і корпусу");
        AddOperationInternal("OP-FLASH", 18m, 1.40m, "Прошивка BIOS і стрес-тест");
        AddOperationInternal("OP-PACK", 40m, 1.00m, "Пакування та пломбування", isPacking: true);
        AddOperationInternal("OP-SOLD", 60m, 1.00m, "ПРОДАНО (Відвантаження)", isFinalSale: true);

        AddWorkerInternal("EMP-101", "Олександр Коваленко");
        AddWorkerInternal("EMP-102", "Дмитро Бондаренко");
    }

    private bool HandleCommand(string input)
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
                HandleAddWorker(parts);
                return false;

            case "add-op":
                HandleAddOperation(parts);
                return false;

            case "scan":
                HandleScan(parts);
                return false;

            case "board":
                HandleBoard(parts);
                return false;

            case "workers":
                HandleListWorkers();
                return false;

            case "ops":
                HandleListOperations();
                return false;

            case "shift-next":
                HandleNextShift();
                return false;

            default:
                Log("ERR", ConsoleColor.Red, $"Невідома команда '{parts[0]}'. Введіть 'help' для списку команд.");
                return false;
        }
    }

    private void HandleAddWorker(string[] parts)
    {
        if (parts.Length < 3)
        {
            Log("ERR", ConsoleColor.Red, "Формат: add-worker <бейдж> <ПІБ>");
            return;
        }

        var badge = parts[1].Trim().ToUpperInvariant();
        if (_employeesByBadge.ContainsKey(badge))
        {
            Log("ERR", ConsoleColor.Red, $"Робітник із бейджем {badge} вже існує.");
            return;
        }

        var fullName = string.Join(' ', parts.Skip(2));
        var worker = AddWorkerInternal(badge, fullName);
        Log("EMP+", ConsoleColor.Green, $"Додано робітника #{worker.Id}: {worker.BadgeCode} — {worker.FullName}");
    }

    private void HandleAddOperation(string[] parts)
    {
        if (parts.Length < 5)
        {
            Log("ERR", ConsoleColor.Red, "Формат: add-op <код> <норма/год> <коеф_КПІ> <назва>");
            return;
        }

        var code = parts[1].Trim().ToUpperInvariant();
        if (_operationsByCode.ContainsKey(code))
        {
            Log("ERR", ConsoleColor.Red, $"Операція з кодом {code} вже існує.");
            return;
        }

        if (!TryParseDecimal(parts[2], out var normPerHour) || normPerHour <= 0m)
        {
            Log("ERR", ConsoleColor.Red, "Невірна норма за годину (має бути > 0).");
            return;
        }

        if (!TryParseDecimal(parts[3], out var kpiWeight) || kpiWeight <= 0m)
        {
            Log("ERR", ConsoleColor.Red, "Невірний коефіцієнт КПІ (має бути > 0).");
            return;
        }

        var name = string.Join(' ', parts.Skip(4));
        var op = AddOperationInternal(code, normPerHour, kpiWeight, name);
        Log("OP+", ConsoleColor.Magenta, $"Додано операцію #{op.Id}: {op.Code} ({op.Name}) | норма {op.NormPerHour}/год | вага {op.KpiWeight}");
    }

    private void HandleScan(string[] parts)
    {
        if (parts.Length < 4)
        {
            Log("ERR", ConsoleColor.Red, "Формат: scan <бейдж> <код_операції> <кількість> [брак]");
            return;
        }

        var badge = parts[1].Trim().ToUpperInvariant();
        var opCode = parts[2].Trim().ToUpperInvariant();

        if (!_employeesByBadge.TryGetValue(badge, out var worker))
        {
            Log("ERR", ConsoleColor.Red, $"Робітника {badge} не знайдено.");
            return;
        }

        if (!_operationsByCode.TryGetValue(opCode, out var operation))
        {
            Log("ERR", ConsoleColor.Red, $"Операцію {opCode} не знайдено.");
            return;
        }

        if (!TryParseDecimal(parts[3], out var goodQty) || goodQty < 0m)
        {
            Log("ERR", ConsoleColor.Red, "Невірна кількість виробів.");
            return;
        }

        var defectQty = 0m;
        if (parts.Length >= 5 && (!TryParseDecimal(parts[4], out defectQty) || defectQty < 0m))
        {
            Log("ERR", ConsoleColor.Red, "Невірна кількість браку.");
            return;
        }

        var now = DateTimeOffset.UtcNow;
        var stats = _cache.ApplyScan(CurrentShift.Id, worker.Id, operation.Id, goodQty, defectQty, now);
        var kpi = KpiCalculator.Calculate(stats, operation, 1m);

        Log("SCAN", ConsoleColor.Cyan, $"{worker.BadgeCode} ({worker.FullName}) -> {operation.Code} | +{goodQty} шт., брак +{defectQty} | всього палет: {stats.PalletsCount}");
        Log("KPI", ConsoleColor.Yellow, $"{worker.BadgeCode}/{operation.Code}: всього {stats.GoodQty} шт. (брак {stats.DefectQty}) | темп {kpi.ExecutionRate:P0} | якість {kpi.QualityFactor:P0} | KPI = {kpi.Score}");
    }

    private void HandleBoard(string[] parts)
    {
        if (parts.Length >= 2)
        {
            var badge = parts[1].Trim().ToUpperInvariant();
            if (!_employeesByBadge.TryGetValue(badge, out var worker))
            {
                Log("ERR", ConsoleColor.Red, $"Робітника {badge} не знайдено.");
                return;
            }

            var workerStats = _cache.GetEmployeeStats(worker.Id);
            PrintWorkerBoard(worker, workerStats);
            return;
        }

        var snapshot = _cache.GetBoardSnapshot();
        Log("INFO", ConsoleColor.Cyan, $"Зріз хеш-таблиці для зміни #{CurrentShift.Id} ({CurrentShift.Name}):");

        if (snapshot.Count == 0)
        {
            Console.WriteLine("  (поки що немає жодного скану в цій зміні)");
            return;
        }

        foreach (var entry in snapshot.OrderBy(e => e.Key))
        {
            if (_employeesById.TryGetValue(entry.Key, out var worker))
            {
                PrintWorkerBoard(worker, entry.Value);
            }
        }
    }

    private void PrintWorkerBoard(Employee worker, IReadOnlyDictionary<int, OperationStats> statsByOperation)
    {
        Console.WriteLine($"  [{worker.BadgeCode}] {worker.FullName}:");
        if (statsByOperation.Count == 0)
        {
            Console.WriteLine("    - немає даних");
            return;
        }

        foreach (var opEntry in statsByOperation.OrderBy(e => e.Key))
        {
            if (_operationsById.TryGetValue(opEntry.Key, out var op))
            {
                var kpi = KpiCalculator.Calculate(opEntry.Value, op, 1m);
                Console.WriteLine($"    - {op.Code,-10} ({op.Name}): good={opEntry.Value.GoodQty}, defect={opEntry.Value.DefectQty}, pallets={opEntry.Value.PalletsCount}, KPI={kpi.Score}");
            }
        }
    }

    private void HandleListWorkers()
    {
        Log("INFO", ConsoleColor.Cyan, "Список робітників:");
        foreach (var worker in _employeesById.Values.OrderBy(w => w.Id))
        {
            Console.WriteLine($"  #{worker.Id} {worker.BadgeCode,-10} {worker.FullName}");
        }
    }

    private void HandleListOperations()
    {
        Log("INFO", ConsoleColor.Cyan, "Список операцій:");
        foreach (var op in _operationsById.Values.OrderBy(o => o.SequenceOrder))
        {
            Console.WriteLine($"  #{op.Id} {op.Code,-10} {op.Name} | норма={op.NormPerHour}/год | вага={op.KpiWeight}");
        }
    }

    private void HandleNextShift()
    {
        var previous = _shifts[_activeShiftIndex];
        _shifts[_activeShiftIndex] = previous with { EndedAt = DateTimeOffset.UtcNow, IsActive = false };

        _activeShiftIndex++;
        if (_activeShiftIndex >= _shifts.Count)
        {
            var nextOrder = _shifts.Count + 1;
            _shifts.Add(new Shift(nextOrder, nextOrder, $"Зміна {nextOrder}", DateTimeOffset.UtcNow, null, true));
        }
        else
        {
            var current = _shifts[_activeShiftIndex];
            _shifts[_activeShiftIndex] = current with { StartedAt = DateTimeOffset.UtcNow, IsActive = true };
        }

        var next = CurrentShift;
        _cache.ResetForShift(next.Id);
        Log("SHIFT", ConsoleColor.Blue, $"Перемкнуто на зміну #{next.Id}: {next.Name}. Хеш-таблицю в RAM очищено.");
    }

    private Employee AddWorkerInternal(string badge, string fullName)
    {
        var id = Interlocked.Increment(ref _nextEmployeeId) - 1;
        var worker = new Employee(id, fullName, badge, CurrentShift.Id, "Оператор");
        _employeesByBadge[badge] = worker;
        _employeesById[id] = worker;
        return worker;
    }

    private Operation AddOperationInternal(string code, decimal normPerHour, decimal kpiWeight, string name, bool isPacking = false, bool isFinalSale = false)
    {
        var id = Interlocked.Increment(ref _nextOperationId) - 1;
        var op = new Operation(id, code, name, id, normPerHour, kpiWeight, isPacking, isFinalSale);
        _operationsByCode[code] = op;
        _operationsById[id] = op;
        return op;
    }

    private static bool TryParseDecimal(string raw, out decimal value)
    {
        var normalized = raw.Trim().Replace(',', '.');
        return decimal.TryParse(normalized, NumberStyles.Number, CultureInfo.InvariantCulture, out value);
    }

    private static void PrintHelp()
    {
        Console.WriteLine("Команди:");
        Console.WriteLine("  add-worker <бейдж> <ПІБ>                     - додати робітника на льоту");
        Console.WriteLine("  add-op <код> <норма/год> <вага_КПІ> <назва>  - додати новий тип роботи на льоту");
        Console.WriteLine("  scan <бейдж> <код_опер> <кількість> [брак]   - зафіксувати виробіток");
        Console.WriteLine("  board [бейдж]                                - показати хеш-таблицю та KPI");
        Console.WriteLine("  workers | ops                                - переглянути довідники");
        Console.WriteLine("  shift-next                                   - перемкнути зміну");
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
