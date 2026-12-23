using KpiSystem.Domain;
using KpiSystem.Storage;

namespace KpiSystem.Ingestion;

public sealed record PalletScanCommand(
    string BadgeCode,
    string OperationCode,
    string PalletQrCode,
    decimal DefectQty = 0m,
    decimal? OverrideGoodQty = null,
    DateTimeOffset? OccurredAtUtc = null);

public sealed class ScanIngestionService
{
    private readonly KpiEngineService _engineService;
    private readonly IPaceLimiter _paceLimiter;
    private readonly TimeProvider _timeProvider;

    public ScanIngestionService(
        KpiEngineService engineService,
        IPaceLimiter paceLimiter,
        TimeProvider? timeProvider = null)
    {
        _engineService = engineService;
        _paceLimiter = paceLimiter;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<ScanOutcome> IngestPalletScanAsync(
        PalletScanCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var employee = await _engineService.ResolveEmployeeAsync(command.BadgeCode, cancellationToken);
        if (employee is null || !employee.IsActive)
        {
            return new ScanOutcome(
                false,
                "NOT_FOUND",
                $"Робітника {command.BadgeCode} не знайдено або він неактивний.",
                null,
                null,
                null);
        }

        var operation = await _engineService.ResolveOperationAsync(command.OperationCode, cancellationToken);
        TimeSpan? operationMinInterval = operation?.MinSecondsBetweenScans is > 0
            ? TimeSpan.FromSeconds(operation.MinSecondsBetweenScans.Value)
            : null;

        var timestampUtc = command.OccurredAtUtc ?? _timeProvider.GetUtcNow();
        var paceResult = _paceLimiter.TryAcquire(employee.BadgeCode, timestampUtc, operationMinInterval);
        if (!paceResult.IsAllowed)
        {
            return new ScanOutcome(
                false,
                paceResult.RejectionCode,
                paceResult.RejectionReason,
                null,
                null,
                null);
        }

        var outcome = await _engineService.RecordPalletScanAsync(
            employee.BadgeCode,
            command.OperationCode,
            command.PalletQrCode,
            command.DefectQty,
            command.OverrideGoodQty,
            cancellationToken);

        if (!outcome.Success)
        {
            _paceLimiter.ReleaseAttempt(employee.BadgeCode, timestampUtc);
        }

        return outcome;
    }
}
