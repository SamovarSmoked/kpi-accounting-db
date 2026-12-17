using KpiSystem.Domain;

namespace KpiSystem.UnitTests;

public sealed class KpiCalculatorTests
{
    private static readonly Operation SampleOperation = new(
        1,
        "OP-PCB",
        "Монтаж плати",
        1,
        20m,
        1.5m);

    [Fact]
    public void Calculate_ReturnsExpectedScore_WhenNoDefects()
    {
        var stats = new OperationStats(40m, 0m, 2, DateTimeOffset.UtcNow);

        var result = KpiCalculator.Calculate(stats, SampleOperation, 2m);

        Assert.Equal(1.0000m, result.ExecutionRate);
        Assert.Equal(1.0000m, result.QualityFactor);
        Assert.Equal(150.00m, result.Score);
    }

    [Fact]
    public void Calculate_AppliesQualityPenalty_WhenDefectsPresent()
    {
        var stats = new OperationStats(18m, 2m, 1, DateTimeOffset.UtcNow);

        var result = KpiCalculator.Calculate(stats, SampleOperation, 1m);

        Assert.Equal(0.9000m, result.ExecutionRate);
        Assert.Equal(0.9000m, result.QualityFactor);
        Assert.Equal(121.50m, result.Score);
    }

    [Fact]
    public void Calculate_ReturnsZeroScore_WhenTotalQuantityIsZero()
    {
        var stats = new OperationStats(0m, 0m, 0, DateTimeOffset.UtcNow);

        var result = KpiCalculator.Calculate(stats, SampleOperation, 1m);

        Assert.Equal(0m, result.ExecutionRate);
        Assert.Equal(1m, result.QualityFactor);
        Assert.Equal(0m, result.Score);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public void Calculate_Throws_WhenHoursWorkedNotPositive(decimal hoursWorked)
    {
        var stats = new OperationStats(20m, 0m, 1, DateTimeOffset.UtcNow);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            KpiCalculator.Calculate(stats, SampleOperation, hoursWorked));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    public void Calculate_Throws_WhenNormPerHourNotPositive(decimal normPerHour)
    {
        var stats = new OperationStats(20m, 0m, 1, DateTimeOffset.UtcNow);
        var invalidOperation = SampleOperation with { NormPerHour = normPerHour };

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            KpiCalculator.Calculate(stats, invalidOperation, 1m));
    }
}
