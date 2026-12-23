using KpiSystem.Domain;

namespace KpiSystem.UnitTests;

public sealed class EarnedHoursCalculatorTests
{
    [Fact]
    public void CalculateShiftSummary_MixedOperations_ComputesEarnedHoursMultiplierAndPay()
    {
        var now = DateTimeOffset.UtcNow;
        var pcb = new Operation(1, "OP-PCB", "Монтаж плати", 1, 20m, 1.2m);
        var pack = new Operation(2, "OP-PACK", "Пакування", 2, 40m, 1.0m, IsPacking: true);

        var entries = new[]
        {
            new OperationWorkEntry(pcb, new OperationStats(60m, 0m, 3, now)),
            new OperationWorkEntry(pack, new OperationStats(160m, 0m, 4, now))
        };

        var auxLogs = new[]
        {
            new AuxiliaryWorkLog(1, 1, 10, 1, now.AddHours(-2), now.AddHours(-1), 60m, "auto_approved", null)
        };

        var summary = EarnedHoursCalculator.CalculateShiftSummary(10, 8m, entries, auxLogs);

        Assert.Equal(7.0000m, summary.ProductionHours);
        Assert.Equal(1.0000m, summary.ApprovedAuxiliaryHours);
        Assert.Equal(7.0000m, summary.EarnedHours);
        Assert.Equal(7.6000m, summary.WeightedEarnedHours);
        Assert.Equal(1.0000m, summary.QualityFactor);
        Assert.Equal(1.0000m, summary.ShiftEfficiency);
        Assert.Equal(1.0000m, summary.KpiMultiplier);

        var pay = EarnedHoursCalculator.CalculateShiftPay(summary, 200m);
        Assert.Equal(1600.00m, pay);
    }

    [Fact]
    public void CalculateShiftSummary_ClampsMultiplierAndIgnoresPendingAuxiliaryUntilApproved()
    {
        var now = DateTimeOffset.UtcNow;
        var op = new Operation(1, "OP-PCB", "Монтаж", 1, 10m, 1.0m);
        var entries = new[] { new OperationWorkEntry(op, new OperationStats(160m, 0m, 8, now)) };

        var logsWithPending = new[]
        {
            new AuxiliaryWorkLog(1, 1, 10, 1, now, now, 60m, "pending_approval", null)
        };

        var highSummary = EarnedHoursCalculator.CalculateShiftSummary(10, 8m, entries, logsWithPending);
        Assert.Equal(8.0000m, highSummary.ProductionHours);
        Assert.Equal(0.0000m, highSummary.ApprovedAuxiliaryHours);
        Assert.Equal(1.0000m, highSummary.PendingAuxiliaryHours);
        Assert.Equal(1.4000m, highSummary.KpiMultiplier);

        var lowEntries = new[] { new OperationWorkEntry(op, new OperationStats(20m, 0m, 1, now)) };
        var lowSummary = EarnedHoursCalculator.CalculateShiftSummary(10, 8m, lowEntries, []);
        Assert.Equal(0.8000m, lowSummary.KpiMultiplier);
    }

    [Fact]
    public void TimeBoxPolicies_CompareShiftRatioVsFixedMinutes()
    {
        var ratioPolicy = new ShiftRatioTimeBoxPolicy(0.15m);
        var fixedPolicy = new FixedMinutesTimeBoxPolicy(60m);

        Assert.Equal(72.00m, ratioPolicy.GetAllowedAutoMinutes(8m));
        Assert.Equal(108.00m, ratioPolicy.GetAllowedAutoMinutes(12m));
        Assert.Equal(60m, fixedPolicy.GetAllowedAutoMinutes(8m));
        Assert.Equal(60m, fixedPolicy.GetAllowedAutoMinutes(12m));

        var task = new AuxiliaryTask(1, "AUX-TRAY", "Тара", true, 15m, false);
        Assert.Equal("auto_approved", EarnedHoursCalculator.DetermineAuxiliaryStatus(task, 55m, 15m, 8m, ratioPolicy));
        Assert.Equal("pending_approval", EarnedHoursCalculator.DetermineAuxiliaryStatus(task, 55m, 15m, 8m, fixedPolicy));
    }

    [Fact]
    public void CalculateShiftSummary_CapsApprovedAuxHours_AndPreventsDoublePayment()
    {
        var now = DateTimeOffset.UtcNow;
        var logs = new[]
        {
            new AuxiliaryWorkLog(1, 1, 10, 1, now.AddHours(-1), now, 90m, "auto_approved", null)
        };

        var summary = EarnedHoursCalculator.CalculateShiftSummary(10, 1m, [], logs);
        Assert.Equal(1.0000m, summary.ApprovedAuxiliaryHours);
        Assert.Equal(0.0000m, summary.ProductionHours);
        Assert.Equal(1.0000m, summary.KpiMultiplier);

        var pay = EarnedHoursCalculator.CalculateShiftPay(summary, 200m);
        Assert.Equal(200.00m, pay);
    }

    [Fact]
    public void CalculateShiftSummary_IdleDuringProductionHours_ReturnsMinMultiplier()
    {
        var summary = EarnedHoursCalculator.CalculateShiftSummary(10, 4m, [], []);
        Assert.Equal(4.0000m, summary.ProductionHours);
        Assert.Equal(0.0000m, summary.ShiftEfficiency);
        Assert.Equal(0.8000m, summary.KpiMultiplier);
    }

    [Fact]
    public void CalculateElapsedShiftHours_ClampsToMinOneHourAndStandardShiftHours()
    {
        var start = new DateTimeOffset(2026, 12, 23, 8, 0, 0, TimeSpan.Zero);

        Assert.Equal(1.0000m, EarnedHoursCalculator.CalculateElapsedShiftHours(start, start.AddMinutes(10), 8m));
        Assert.Equal(3.5000m, EarnedHoursCalculator.CalculateElapsedShiftHours(start, start.AddHours(3.5), 8m));
        Assert.Equal(8.0000m, EarnedHoursCalculator.CalculateElapsedShiftHours(start, start.AddDays(5), 8m));
    }
}
