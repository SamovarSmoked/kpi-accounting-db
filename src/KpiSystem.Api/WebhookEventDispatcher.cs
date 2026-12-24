using System.Net.Http.Json;
using KpiSystem.Domain.Policies;

namespace KpiSystem.Api;

public sealed class WebhookEventDispatcher : IDomainEventDispatcher
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IReadOnlyList<string> _endpoints;
    private readonly ILogger<WebhookEventDispatcher> _logger;

    public WebhookEventDispatcher(
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<WebhookEventDispatcher> logger)
    {
        _httpClientFactory = httpClientFactory;
        _endpoints = configuration.GetSection("Webhooks:Endpoints").Get<string[]>()?
            .Where(endpoint => !string.IsNullOrWhiteSpace(endpoint))
            .Select(endpoint => endpoint.Trim())
            .ToArray()
            ?? [];
        _logger = logger;
    }

    public async Task DispatchAsync(FactoryDomainEvent domainEvent, CancellationToken cancellationToken = default)
    {
        if (_endpoints.Count == 0)
        {
            return;
        }

        using var client = _httpClientFactory.CreateClient("FactoryWebhooks");
        client.Timeout = TimeSpan.FromSeconds(3);

        foreach (var endpoint in _endpoints)
        {
            try
            {
                using var response = await client.PostAsJsonAsync(endpoint, domainEvent, cancellationToken);
                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning(
                        "Webhook {Endpoint} returned status {StatusCode} for event {EventType}.",
                        endpoint,
                        (int)response.StatusCode,
                        domainEvent.EventType);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Webhook delivery failed for {Endpoint} and event {EventType}.",
                    endpoint,
                    domainEvent.EventType);
            }
        }
    }
}
