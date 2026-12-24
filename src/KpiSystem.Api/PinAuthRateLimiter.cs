namespace KpiSystem.Api;

public sealed class PinAuthRateLimiter
{
    private const int PruneThreshold = 64;

    private readonly int _maxFailedAttempts;
    private readonly TimeSpan _window;
    private readonly object _syncRoot = new();
    private readonly Dictionary<string, Queue<DateTimeOffset>> _failuresByKey = new(StringComparer.OrdinalIgnoreCase);

    public PinAuthRateLimiter(int maxFailedAttempts = 5, TimeSpan? window = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maxFailedAttempts, 0);
        _maxFailedAttempts = maxFailedAttempts;
        _window = window ?? TimeSpan.FromSeconds(60);
        if (_window <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(window));
        }
    }

    public bool IsLockedOut(string key, DateTimeOffset nowUtc, out int retryAfterSeconds)
    {
        var normalizedKey = NormalizeKey(key);
        lock (_syncRoot)
        {
            if (!_failuresByKey.TryGetValue(normalizedKey, out var queue))
            {
                retryAfterSeconds = 0;
                return false;
            }

            Prune(queue, nowUtc);
            if (queue.Count < _maxFailedAttempts)
            {
                if (queue.Count == 0)
                {
                    _failuresByKey.Remove(normalizedKey);
                }

                retryAfterSeconds = 0;
                return false;
            }

            var oldest = queue.Peek();
            var remaining = (oldest + _window) - nowUtc;
            retryAfterSeconds = Math.Max(1, (int)Math.Ceiling(remaining.TotalSeconds));
            return true;
        }
    }

    public void RecordFailure(string key, DateTimeOffset nowUtc)
    {
        var normalizedKey = NormalizeKey(key);
        lock (_syncRoot)
        {
            if (_failuresByKey.Count > PruneThreshold)
            {
                PruneStaleKeys(nowUtc);
            }

            if (!_failuresByKey.TryGetValue(normalizedKey, out var queue))
            {
                queue = new Queue<DateTimeOffset>();
                _failuresByKey[normalizedKey] = queue;
            }

            Prune(queue, nowUtc);
            queue.Enqueue(nowUtc);
        }
    }

    public void Reset(string key)
    {
        var normalizedKey = NormalizeKey(key);
        lock (_syncRoot)
        {
            _failuresByKey.Remove(normalizedKey);
        }
    }

    private void PruneStaleKeys(DateTimeOffset nowUtc)
    {
        List<string>? expiredKeys = null;
        foreach (var pair in _failuresByKey)
        {
            Prune(pair.Value, nowUtc);
            if (pair.Value.Count == 0)
            {
                expiredKeys ??= [];
                expiredKeys.Add(pair.Key);
            }
        }

        if (expiredKeys is null)
        {
            return;
        }

        foreach (var expiredKey in expiredKeys)
        {
            _failuresByKey.Remove(expiredKey);
        }
    }

    private void Prune(Queue<DateTimeOffset> queue, DateTimeOffset nowUtc)
    {
        var cutoff = nowUtc - _window;
        while (queue.Count > 0 && queue.Peek() <= cutoff)
        {
            queue.Dequeue();
        }
    }

    private static string NormalizeKey(string key)
    {
        return string.IsNullOrWhiteSpace(key) ? "local" : key.Trim();
    }
}
