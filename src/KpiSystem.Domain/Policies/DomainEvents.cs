namespace KpiSystem.Domain.Policies;

public sealed record FactoryDomainEvent(
    string EventType,
    DateTimeOffset OccurredAtUtc,
    int ShiftId,
    IReadOnlyDictionary<string, object?> Payload);

public interface IDomainEventDispatcher
{
    Task DispatchAsync(FactoryDomainEvent domainEvent, CancellationToken cancellationToken = default);
}

public sealed class NoOpDomainEventDispatcher : IDomainEventDispatcher
{
    public Task DispatchAsync(FactoryDomainEvent domainEvent, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
}
