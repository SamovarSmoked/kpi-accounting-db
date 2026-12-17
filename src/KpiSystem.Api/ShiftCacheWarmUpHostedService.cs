using KpiSystem.Storage;

namespace KpiSystem.Api;

public sealed class ShiftCacheWarmUpHostedService : IHostedService
{
    private readonly KpiEngineService _engineService;

    public ShiftCacheWarmUpHostedService(KpiEngineService engineService)
    {
        _engineService = engineService;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await _engineService.WarmUpAsync(cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
