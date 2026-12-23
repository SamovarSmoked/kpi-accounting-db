using KpiSystem.Domain;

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

    public Task<Employee?> ResolveEmployeeAsync(string badgeCode, CancellationToken cancellationToken = default)
    {
        return _repository.GetEmployeeByBadgeAsync(badgeCode, cancellationToken);
    }

    public Task<Operation?> ResolveOperationAsync(string operationCode, CancellationToken cancellationToken = default)
    {
        return _repository.GetOperationByCodeAsync(operationCode, cancellationToken);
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

        var scannedAtUtc = DateTimeOffset.UtcNow;
        var atomicResult = await _repository.RecordPalletScanAtomicAsync(
            shift.Id,
            employee,
            operation,
            palletQr,
            defectQty,
            overrideGoodQty,
            scannedAtUtc,
            cancellationToken);

        if (!atomicResult.Success)
        {
            return new ScanOutcome(false, atomicResult.ErrorCode, atomicResult.ErrorMessage, null, null, null);
        }

        var updatedStats = _cache.TryApplyScan(
                shift.Id,
                employee.Id,
                operation.Id,
                atomicResult.GoodQty,
                atomicResult.DefectQty,
                scannedAtUtc)
            ?? new OperationStats(atomicResult.GoodQty, atomicResult.DefectQty, 1, scannedAtUtc);

        var hoursWorked = EarnedHoursCalculator.CalculateElapsedShiftHours(shift.StartedAt, scannedAtUtc);
        var kpi = KpiCalculator.Calculate(updatedStats, operation, hoursWorked);

        return new ScanOutcome(true, null, null, updatedStats, kpi, atomicResult.Sale);
    }

    public async Task<Shift> SwitchToNextShiftAsync(CancellationToken cancellationToken = default)
    {
        var nextShift = await _repository.SwitchToNextShiftAsync(cancellationToken);
        _cache.ResetForShift(nextShift.Id);
        return nextShift;
    }
}
