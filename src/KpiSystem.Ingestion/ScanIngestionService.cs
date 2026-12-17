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

        var timestampUtc = command.OccurredAtUtc ?? _timeProvider.GetUtcNow();
        var paceResult = _paceLimiter.TryAcquire(command.BadgeCode, timestampUtc);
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

        return await _engineService.RecordPalletScanAsync(
            command.BadgeCode,
            command.OperationCode,
            command.PalletQrCode,
            command.DefectQty,
            command.OverrideGoodQty,
            cancellationToken);
    }
}
