using KpiSystem.Domain;
using Npgsql;

namespace KpiSystem.Storage;

public sealed class KpiEngineService
{
    private readonly IKpiRepository _repository;
    private readonly IShiftBoardCache _cache;

    public KpiEngineService(IKpiRepository repository, IShiftBoardCache cache)
    {
        _repository = repository;
        _cache = cache;
    }

    public async Task<Shift> WarmUpAsync(CancellationToken cancellationToken = default)
    {
        var shift = await _repository.GetActiveShiftAsync(cancellationToken);
        var rows = await _repository.GetShiftAggregatesAsync(shift.Id, cancellationToken);
        _cache.WarmUp(shift.Id, rows);
        return shift;
    }

    public async Task<ScanOutcome> RecordPalletScanAsync(
        string badgeCode,
        string operationCode,
        string palletQr,
        decimal defectQty = 0m,
        decimal? overrideGoodQty = null,
        CancellationToken cancellationToken = default)
    {
        if (defectQty < 0m)
        {
            return new ScanOutcome(false, "INVALID_QTY", "Кількість браку не може бути від'ємною.", null, null, null);
        }

        var shift = await _repository.GetActiveShiftAsync(cancellationToken);
        var employee = await _repository.GetEmployeeByBadgeAsync(badgeCode, cancellationToken);
        if (employee is null || !employee.IsActive)
        {
            return new ScanOutcome(false, "NOT_FOUND", $"Робітника {badgeCode} не знайдено або він неактивний.", null, null, null);
        }

        var operation = await _repository.GetOperationByCodeAsync(operationCode, cancellationToken);
        if (operation is null || !operation.IsActive)
        {
            return new ScanOutcome(false, "NOT_FOUND", $"Операцію {operationCode} не знайдено або вона неактивна.", null, null, null);
        }

        var pallet = await _repository.GetPalletByQrAsync(palletQr, cancellationToken);
        if (pallet is null)
        {
            return new ScanOutcome(false, "NOT_FOUND", $"Палету {palletQr} не знайдено.", null, null, null);
        }

        if (operation.IsFinalSale && !string.Equals(pallet.Status, "packed", StringComparison.OrdinalIgnoreCase))
        {
            return new ScanOutcome(
                false,
                "NOT_PACKED",
                $"Палета {pallet.QrCode} має статус '{pallet.Status}'. Для ПРОДАНО потрібен статус 'packed'.",
                null,
                null,
                null);
        }

        var goodQty = overrideGoodQty ?? Math.Max(0m, pallet.PlannedQty - defectQty);
        if (goodQty < 0m)
        {
            return new ScanOutcome(false, "INVALID_QTY", "Кількість якісних виробів не може бути від'ємною.", null, null, null);
        }

        var scannedAtUtc = DateTimeOffset.UtcNow;
        long scanEventId;
        try
        {
            scanEventId = await _repository.InsertScanEventAsync(
                shift.Id,
                employee.Id,
                operation.Id,
                pallet.Id,
                goodQty,
                defectQty,
                scannedAtUtc,
                operation.Version,
                cancellationToken);
        }
        catch (PostgresException postgresException) when (postgresException.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            return new ScanOutcome(
                false,
                "DUPLICATE_SCAN",
                $"Палета {pallet.QrCode} вже була проведена по операції {operation.Code}.",
                null,
                null,
                null);
        }

        var updatedStats = _cache.ApplyScan(shift.Id, employee.Id, operation.Id, goodQty, defectQty, scannedAtUtc);
        var hoursWorked = Math.Max(1m, (decimal)(scannedAtUtc - shift.StartedAt).TotalHours);
        var kpi = KpiCalculator.Calculate(updatedStats, operation, hoursWorked);

        SaleEntry? sale = null;
        if (operation.IsFinalSale)
        {
            sale = await _repository.GetSaleByScanEventIdAsync(scanEventId, cancellationToken);
        }

        return new ScanOutcome(true, null, null, updatedStats, kpi, sale);
    }

    public async Task<Shift> SwitchToNextShiftAsync(CancellationToken cancellationToken = default)
    {
        var nextShift = await _repository.SwitchToNextShiftAsync(cancellationToken);
        _cache.ResetForShift(nextShift.Id);
        return nextShift;
    }
}
