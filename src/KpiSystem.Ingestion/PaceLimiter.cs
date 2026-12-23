using System.Collections.Concurrent;

namespace KpiSystem.Ingestion;

public sealed record PaceLimiterOptions
{
    public static PaceLimiterOptions Default { get; } = new(
        TimeSpan.FromSeconds(2),
        20,
        TimeSpan.FromMinutes(1));

    public PaceLimiterOptions(
        TimeSpan minimumIntervalBetweenScans,
        int maxScansPerWindow,
        TimeSpan windowDuration)
    {
        if (minimumIntervalBetweenScans < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(minimumIntervalBetweenScans));
        }

        if (maxScansPerWindow <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxScansPerWindow));
        }

        if (windowDuration <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(windowDuration));
        }

        MinimumIntervalBetweenScans = minimumIntervalBetweenScans;
        MaxScansPerWindow = maxScansPerWindow;
        WindowDuration = windowDuration;
    }

    public TimeSpan MinimumIntervalBetweenScans { get; init; }
    public int MaxScansPerWindow { get; init; }
    public TimeSpan WindowDuration { get; init; }
}

public sealed record PaceCheckResult(
    bool IsAllowed,
    string? RejectionCode,
    string? RejectionReason,
    TimeSpan? RetryAfter)
{
    public static PaceCheckResult Allowed { get; } = new(true, null, null, null);
}

public interface IPaceLimiter
{
    PaceCheckResult TryAcquire(string badgeCode, DateTimeOffset timestampUtc, TimeSpan? minimumIntervalOverride = null);
    void ReleaseAttempt(string badgeCode, DateTimeOffset timestampUtc);
    void Reset();
    void ResetEmployee(string badgeCode);
}

public sealed class SlidingWindowPaceLimiter : IPaceLimiter
{
    private readonly PaceLimiterOptions _options;
    private readonly ConcurrentDictionary<string, EmployeeScanWindow> _windows = new(StringComparer.OrdinalIgnoreCase);

    public SlidingWindowPaceLimiter(PaceLimiterOptions? options = null)
    {
        _options = options ?? PaceLimiterOptions.Default;
    }

    public PaceCheckResult TryAcquire(string badgeCode, DateTimeOffset timestampUtc, TimeSpan? minimumIntervalOverride = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(badgeCode);

        var normalizedBadge = badgeCode.Trim();
        var window = _windows.GetOrAdd(normalizedBadge, static _ => new EmployeeScanWindow());

        return window.TryAcquire(normalizedBadge, timestampUtc, _options, minimumIntervalOverride);
    }

    public void ReleaseAttempt(string badgeCode, DateTimeOffset timestampUtc)
    {
        if (string.IsNullOrWhiteSpace(badgeCode))
        {
            return;
        }

        if (_windows.TryGetValue(badgeCode.Trim(), out var window))
        {
            window.ReleaseAttempt(timestampUtc);
        }
    }

    public void Reset()
    {
        _windows.Clear();
    }

    public void ResetEmployee(string badgeCode)
    {
        if (string.IsNullOrWhiteSpace(badgeCode))
        {
            return;
        }

        _windows.TryRemove(badgeCode.Trim(), out _);
    }

    private sealed class EmployeeScanWindow
    {
        private readonly object _syncRoot = new();
        private readonly List<DateTimeOffset> _acceptedTimestamps = new();
        private DateTimeOffset? _lastAcceptedAt;

        public PaceCheckResult TryAcquire(
            string badgeCode,
            DateTimeOffset timestampUtc,
            PaceLimiterOptions options,
            TimeSpan? minimumIntervalOverride)
        {
            lock (_syncRoot)
            {
                var effectiveMinInterval = options.MinimumIntervalBetweenScans;
                if (minimumIntervalOverride.HasValue &&
                    options.MinimumIntervalBetweenScans > TimeSpan.Zero &&
                    minimumIntervalOverride.Value > effectiveMinInterval)
                {
                    effectiveMinInterval = minimumIntervalOverride.Value;
                }

                if (_lastAcceptedAt.HasValue)
                {
                    var elapsedSinceLast = timestampUtc - _lastAcceptedAt.Value;
                    if (elapsedSinceLast < effectiveMinInterval)
                    {
                        var retryAfter = effectiveMinInterval - elapsedSinceLast;
                        if (retryAfter < TimeSpan.Zero)
                        {
                            retryAfter = TimeSpan.Zero;
                        }

                        return new PaceCheckResult(
                            false,
                            "PACE_TOO_FAST",
                            $"Занадто швидке сканування для працівника {badgeCode}. Зачекайте {retryAfter.TotalSeconds:F1} с.",
                            retryAfter);
                    }
                }

                while (_acceptedTimestamps.Count > 0 &&
                       timestampUtc - _acceptedTimestamps[0] >= options.WindowDuration)
                {
                    _acceptedTimestamps.RemoveAt(0);
                }

                if (_acceptedTimestamps.Count >= options.MaxScansPerWindow)
                {
                    var oldestInWindow = _acceptedTimestamps[0];
                    var retryAfter = (oldestInWindow + options.WindowDuration) - timestampUtc;
                    if (retryAfter < TimeSpan.Zero)
                    {
                        retryAfter = TimeSpan.Zero;
                    }

                    return new PaceCheckResult(
                        false,
                        "PACE_WINDOW_EXCEEDED",
                        $"Перевищено ліміт {options.MaxScansPerWindow} сканів за {options.WindowDuration.TotalSeconds:F0} с для {badgeCode}.",
                        retryAfter);
                }

                _acceptedTimestamps.Add(timestampUtc);
                _lastAcceptedAt = timestampUtc;
                return PaceCheckResult.Allowed;
            }
        }

        public void ReleaseAttempt(DateTimeOffset timestampUtc)
        {
            lock (_syncRoot)
            {
                var index = _acceptedTimestamps.LastIndexOf(timestampUtc);
                if (index < 0)
                {
                    return;
                }

                _acceptedTimestamps.RemoveAt(index);
                _lastAcceptedAt = _acceptedTimestamps.Count > 0 ? _acceptedTimestamps[^1] : null;
            }
        }
    }
}
