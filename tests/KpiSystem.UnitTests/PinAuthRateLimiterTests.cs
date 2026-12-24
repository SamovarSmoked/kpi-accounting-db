using KpiSystem.Api;
using KpiSystem.Domain;

namespace KpiSystem.UnitTests;

public sealed class PinAuthRateLimiterTests
{
    [Fact]
    public void RecordFailure_LocksOutAfterMaxAttempts_AndResetsAfterWindow()
    {
        var limiter = new PinAuthRateLimiter(maxFailedAttempts: 5, window: TimeSpan.FromSeconds(60));
        var start = new DateTimeOffset(2026, 12, 24, 9, 0, 0, TimeSpan.Zero);

        for (var attempt = 0; attempt < 4; attempt++)
        {
            limiter.RecordFailure("127.0.0.1", start.AddSeconds(attempt));
            Assert.False(limiter.IsLockedOut("127.0.0.1", start.AddSeconds(attempt), out _));
        }

        limiter.RecordFailure("127.0.0.1", start.AddSeconds(4));
        Assert.True(limiter.IsLockedOut("127.0.0.1", start.AddSeconds(10), out var retryAfter));
        Assert.True(retryAfter > 0);
        Assert.False(limiter.IsLockedOut("10.0.0.5", start.AddSeconds(10), out _));

        Assert.False(limiter.IsLockedOut("127.0.0.1", start.AddSeconds(61), out _));
    }

    [Fact]
    public void Reset_ClearsPreviousFailures()
    {
        var limiter = new PinAuthRateLimiter(maxFailedAttempts: 3, window: TimeSpan.FromSeconds(60));
        var start = new DateTimeOffset(2026, 12, 24, 9, 0, 0, TimeSpan.Zero);

        limiter.RecordFailure("client-a", start);
        limiter.RecordFailure("client-a", start.AddSeconds(1));
        limiter.RecordFailure("client-a", start.AddSeconds(2));
        Assert.True(limiter.IsLockedOut("client-a", start.AddSeconds(3), out _));

        limiter.Reset("client-a");
        Assert.False(limiter.IsLockedOut("client-a", start.AddSeconds(3), out _));
    }

    [Theory]
    [InlineData(null, SystemRoles.Worker)]
    [InlineData("", SystemRoles.Worker)]
    [InlineData("WORKER", SystemRoles.Worker)]
    [InlineData("supervisor", SystemRoles.Supervisor)]
    [InlineData(" Admin ", SystemRoles.Admin)]
    [InlineData("director", SystemRoles.Director)]
    [InlineData("superadmin", "")]
    public void SystemRoles_Normalize_ValidatesExpectedValues(string? input, string expected)
    {
        Assert.Equal(expected, SystemRoles.Normalize(input));
    }
}
