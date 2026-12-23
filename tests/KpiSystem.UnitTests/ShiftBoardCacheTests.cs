using KpiSystem.Domain;
using KpiSystem.Storage;

namespace KpiSystem.UnitTests;

public sealed class ShiftBoardCacheTests
{
    [Fact]
    public void ApplyScan_CreatesNewOperationsDynamically_AndAggregatesByEmployee()
    {
        var cache = new ShiftBoardCache(1);
        var firstScanTime = new DateTimeOffset(2026, 12, 17, 10, 0, 0, TimeSpan.Zero);
        var secondScanTime = firstScanTime.AddMinutes(5);

        cache.ApplyScan(1, employeeId: 1, operationId: 10, goodQty: 20m, defectQty: 1m, firstScanTime);
        cache.ApplyScan(1, employeeId: 1, operationId: 10, goodQty: 15m, defectQty: 0m, secondScanTime);
        cache.ApplyScan(1, employeeId: 1, operationId: 99, goodQty: 30m, defectQty: 2m, secondScanTime);
        cache.ApplyScan(1, employeeId: 2, operationId: 10, goodQty: 50m, defectQty: 0m, secondScanTime);

        var firstEmployeeStats = cache.GetEmployeeStats(1);
        var secondEmployeeStats = cache.GetEmployeeStats(2);

        Assert.Equal(2, firstEmployeeStats.Count);
        Assert.Equal(35m, firstEmployeeStats[10].GoodQty);
        Assert.Equal(1m, firstEmployeeStats[10].DefectQty);
        Assert.Equal(2, firstEmployeeStats[10].PalletsCount);
        Assert.Equal(secondScanTime, firstEmployeeStats[10].LastScanAt);

        Assert.Equal(30m, firstEmployeeStats[99].GoodQty);
        Assert.Equal(2m, firstEmployeeStats[99].DefectQty);

        Assert.Single(secondEmployeeStats);
        Assert.Equal(50m, secondEmployeeStats[10].GoodQty);
    }

    [Fact]
    public void ApplyScan_Throws_WhenShiftIsNotActive()
    {
        var cache = new ShiftBoardCache(1);

        Assert.Throws<InvalidOperationException>(() =>
            cache.ApplyScan(2, employeeId: 1, operationId: 1, goodQty: 10m, defectQty: 0m, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void WarmUp_And_ResetForShift_ManageStateCleanly()
    {
        var cache = new ShiftBoardCache(1);
        var now = DateTimeOffset.UtcNow;

        cache.WarmUp(2, new[]
        {
            new ShiftBoardRow(3, 4, 100m, 5m, 4, now),
            new ShiftBoardRow(5, 2, 40m, 0m, 2, now)
        });

        Assert.Equal(2, cache.ActiveShiftId);
        var snapshot = cache.GetBoardSnapshot();
        Assert.Equal(2, snapshot.Count);
        Assert.Equal(100m, snapshot[3][4].GoodQty);

        cache.ResetForShift(3);

        Assert.Equal(3, cache.ActiveShiftId);
        Assert.Empty(cache.GetBoardSnapshot());
    }

    [Fact]
    public async Task ApplyScan_IsThreadSafe_UnderHighConcurrency()
    {
        var cache = new ShiftBoardCache(1);
        const int threadCount = 50;
        const int scansPerThread = 200;
        const decimal goodPerScan = 5m;
        const decimal defectPerScan = 1m;
        var baseTime = DateTimeOffset.UtcNow;

        var tasks = Enumerable.Range(0, threadCount).Select(threadIndex => Task.Run(() =>
        {
            for (var scanIndex = 0; scanIndex < scansPerThread; scanIndex++)
            {
                cache.ApplyScan(1, employeeId: 1, operationId: 1, goodPerScan, defectPerScan, baseTime.AddMilliseconds(scanIndex));
            }
        }));

        await Task.WhenAll(tasks);

        var stats = cache.GetEmployeeStats(1)[1];
        Assert.Equal(threadCount * scansPerThread * goodPerScan, stats.GoodQty);
        Assert.Equal(threadCount * scansPerThread * defectPerScan, stats.DefectQty);
        Assert.Equal(threadCount * scansPerThread, stats.PalletsCount);
    }

    [Fact]
    public void TryApplyScan_ReturnsNull_WhenShiftIsNotActive()
    {
        var cache = new ShiftBoardCache(1);

        var result = cache.TryApplyScan(2, employeeId: 1, operationId: 1, goodQty: 10m, defectQty: 0m, DateTimeOffset.UtcNow);

        Assert.Null(result);
    }

    [Fact]
    public async Task TryApplyScan_And_ResetForShift_AreThreadSafeUnderConcurrentSwitch()
    {
        var cache = new ShiftBoardCache(1);
        var now = DateTimeOffset.UtcNow;

        var scanTask = Task.Run(() =>
        {
            for (var index = 0; index < 2000; index++)
            {
                cache.TryApplyScan(1, 1, 1, 1m, 0m, now.AddMilliseconds(index));
            }
        });

        var switchTask = Task.Run(() =>
        {
            for (var shiftId = 2; shiftId <= 50; shiftId++)
            {
                cache.ResetForShift(shiftId);
            }
        });

        await Task.WhenAll(scanTask, switchTask);

        Assert.Equal(50, cache.ActiveShiftId);
        Assert.Empty(cache.GetBoardSnapshot());
    }
}
