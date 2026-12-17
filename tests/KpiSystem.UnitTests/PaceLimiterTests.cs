using KpiSystem.Ingestion;

namespace KpiSystem.UnitTests;

public sealed class PaceLimiterTests
{
    [Fact]
    public void TryAcquire_RejectsSecondScanWithinMinimumInterval()
    {
        var limiter = new SlidingWindowPaceLimiter(new PaceLimiterOptions(
            TimeSpan.FromSeconds(3),
            10,
            TimeSpan.FromMinutes(1)));
        var start = new DateTimeOffset(2026, 12, 17, 10, 0, 0, TimeSpan.Zero);

        var first = limiter.TryAcquire("EMP-101", start);
        var second = limiter.TryAcquire("EMP-101", start.AddSeconds(1.5));

        Assert.True(first.IsAllowed);
        Assert.False(second.IsAllowed);
        Assert.Equal("PACE_TOO_FAST", second.RejectionCode);
        Assert.NotNull(second.RetryAfter);
        Assert.True(second.RetryAfter > TimeSpan.Zero);
        Assert.Equal(TimeSpan.FromSeconds(1.5), second.RetryAfter);
    }

    [Fact]
    public void TryAcquire_AllowsScanAfterMinimumIntervalElapses()
    {
        var limiter = new SlidingWindowPaceLimiter(new PaceLimiterOptions(
            TimeSpan.FromSeconds(2),
            10,
            TimeSpan.FromMinutes(1)));
        var start = new DateTimeOffset(2026, 12, 17, 10, 0, 0, TimeSpan.Zero);

        var first = limiter.TryAcquire("EMP-101", start);
        var second = limiter.TryAcquire("EMP-101", start.AddSeconds(2));

        Assert.True(first.IsAllowed);
        Assert.True(second.IsAllowed);
    }

    [Fact]
    public void TryAcquire_RejectsWhenSlidingWindowLimitExceeded_AndAllowsAfterWindowSlides()
    {
        var limiter = new SlidingWindowPaceLimiter(new PaceLimiterOptions(
            TimeSpan.FromSeconds(1),
            3,
            TimeSpan.FromSeconds(10)));
        var start = new DateTimeOffset(2026, 12, 17, 10, 0, 0, TimeSpan.Zero);

        Assert.True(limiter.TryAcquire("EMP-101", start).IsAllowed);
        Assert.True(limiter.TryAcquire("EMP-101", start.AddSeconds(2)).IsAllowed);
        Assert.True(limiter.TryAcquire("EMP-101", start.AddSeconds(4)).IsAllowed);

        var blocked = limiter.TryAcquire("EMP-101", start.AddSeconds(6));
        Assert.False(blocked.IsAllowed);
        Assert.Equal("PACE_WINDOW_EXCEEDED", blocked.RejectionCode);
        Assert.Equal(TimeSpan.FromSeconds(4), blocked.RetryAfter);

        var afterSlide = limiter.TryAcquire("EMP-101", start.AddSeconds(10));
        Assert.True(afterSlide.IsAllowed);
    }

    [Fact]
    public void TryAcquire_TracksEmployeesIndependently_AndIgnoresBadgeCase()
    {
        var limiter = new SlidingWindowPaceLimiter(new PaceLimiterOptions(
            TimeSpan.FromSeconds(5),
            10,
            TimeSpan.FromMinutes(1)));
        var start = new DateTimeOffset(2026, 12, 17, 10, 0, 0, TimeSpan.Zero);

        Assert.True(limiter.TryAcquire("emp-101", start).IsAllowed);
        Assert.False(limiter.TryAcquire("EMP-101", start.AddSeconds(1)).IsAllowed);
        Assert.True(limiter.TryAcquire("EMP-102", start.AddSeconds(1)).IsAllowed);
    }

    [Fact]
    public async Task TryAcquire_IsThreadSafeUnderConcurrentBurstForSameEmployee()
    {
        var limiter = new SlidingWindowPaceLimiter(new PaceLimiterOptions(
            TimeSpan.FromSeconds(2),
            20,
            TimeSpan.FromMinutes(1)));
        var timestamp = new DateTimeOffset(2026, 12, 17, 10, 0, 0, TimeSpan.Zero);

        var tasks = Enumerable.Range(0, 20)
            .Select(_ => Task.Run(() => limiter.TryAcquire("EMP-101", timestamp)))
            .ToArray();

        var results = await Task.WhenAll(tasks);

        Assert.Equal(1, results.Count(result => result.IsAllowed));
        Assert.Equal(19, results.Count(result => !result.IsAllowed && result.RejectionCode == "PACE_TOO_FAST"));
    }
}
