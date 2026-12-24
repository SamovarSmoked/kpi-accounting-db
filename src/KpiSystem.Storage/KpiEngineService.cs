using KpiSystem.Domain;
using KpiSystem.Domain.Policies;

namespace KpiSystem.Storage;

public sealed class KpiEngineService
{
    private readonly IKpiRepository _repository;
    private readonly IShiftBoardCache _cache;
    private readonly FactoryProfile _factoryProfile;
    private readonly IPalletFlowPolicy _palletFlowPolicy;
    private readonly IDefectDispositionPolicy _defectDispositionPolicy;
    private readonly IDomainEventDispatcher _eventDispatcher;

    public KpiEngineService(IKpiRepository repository, IShiftBoardCache cache)
        : this(repository, cache, null, null, null, null)
    {
    }

    public KpiEngineService(
        IKpiRepository repository,
        IShiftBoardCache cache,
        FactoryProfile? factoryProfile,
        IPalletFlowPolicy? palletFlowPolicy,
        IDefectDispositionPolicy? defectDispositionPolicy,
        IDomainEventDispatcher? eventDispatcher)
    {
        _repository = repository;
        _cache = cache;
        _factoryProfile = factoryProfile ?? FactoryPresets.StandardConveyor;
        _palletFlowPolicy = palletFlowPolicy ?? new SingleScanPalletFlowPolicy();
        _defectDispositionPolicy = defectDispositionPolicy ?? new ScrapOnlyDefectPolicy();
        _eventDispatcher = eventDispatcher ?? new NoOpDomainEventDispatcher();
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

    public Task<ScanOutcome> RecordPalletScanAsync(
        string badgeCode,
        string operationCode,
        string palletQr,
        decimal defectQty = 0m,
        decimal? overrideGoodQty = null,
        CancellationToken cancellationToken = default) =>
        RecordPalletScanAsync(
            badgeCode,
            operationCode,
            palletQr,
            defectQty,
            overrideGoodQty,
            defectReasonCode: null,
            cancellationToken: cancellationToken);

    public async Task<ScanOutcome> RecordPalletScanAsync(
        string badgeCode,
        string operationCode,
        string palletQr,
        decimal defectQty,
        decimal? overrideGoodQty,
        string? defectReasonCode,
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
            defectReasonCode,
            _palletFlowPolicy,
            _defectDispositionPolicy,
            _factoryProfile,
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

        await _eventDispatcher.DispatchAsync(
            new FactoryDomainEvent(
                "ScanRecorded",
                scannedAtUtc,
                shift.Id,
                new Dictionary<string, object?>
                {
                    ["scanEventId"] = atomicResult.ScanEventId,
                    ["employeeId"] = employee.Id,
                    ["badgeCode"] = employee.BadgeCode,
                    ["operationId"] = operation.Id,
                    ["operationCode"] = operation.Code,
                    ["palletQrCode"] = palletQr.Trim(),
                    ["goodQty"] = atomicResult.GoodQty,
                    ["defectQty"] = atomicResult.DefectQty,
                    ["defectReasonCode"] = string.IsNullOrWhiteSpace(defectReasonCode) ? null : defectReasonCode.Trim()
                }),
            cancellationToken);

        var hoursWorked = EarnedHoursCalculator.CalculateElapsedShiftHours(shift.StartedAt, scannedAtUtc);
        var kpi = KpiCalculator.Calculate(updatedStats, operation, hoursWorked);

        return new ScanOutcome(true, null, null, updatedStats, kpi, atomicResult.Sale);
    }

    public async Task<ReverseScanResult> ReverseScanAsync(
        long scanEventId,
        string reversedBy,
        string reasonCode,
        CancellationToken cancellationToken = default)
    {
        var reversedAtUtc = DateTimeOffset.UtcNow;
        var result = await _repository.ReverseScanEventAtomicAsync(
            scanEventId,
            reversedBy,
            reasonCode,
            reversedAtUtc,
            cancellationToken);

        if (!result.Success)
        {
            return result;
        }

        var activeShift = await WarmUpAsync(cancellationToken);

        await _eventDispatcher.DispatchAsync(
            new FactoryDomainEvent(
                "ScanReversed",
                reversedAtUtc,
                result.ShiftId ?? activeShift.Id,
                new Dictionary<string, object?>
                {
                    ["reversalEventId"] = result.ReversalEventId,
                    ["reversedEventId"] = result.ReversedEventId,
                    ["reversedBy"] = reversedBy.Trim(),
                    ["reasonCode"] = reasonCode.Trim()
                }),
            cancellationToken);

        return result;
    }

    public async Task<Shift> SwitchToNextShiftAsync(CancellationToken cancellationToken = default)
    {
        var nextShift = await _repository.SwitchToNextShiftAsync(cancellationToken);
        _cache.ResetForShift(nextShift.Id);
        return nextShift;
    }
}
