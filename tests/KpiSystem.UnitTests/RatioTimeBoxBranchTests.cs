using KpiSystem.Domain;

namespace KpiSystem.UnitTests;

public sealed class RatioTimeBoxBranchTests
{
    [Theory]
    [InlineData(8, 72)]
    [InlineData(10, 90)]
    [InlineData(12, 108)]
    public void ShiftRatio15PercentPolicy_ScalesWithShiftDuration(decimal shiftHours, decimal expectedAllowedMinutes)
    {
        var policy = new ShiftRatioTimeBoxPolicy(0.15m);
        Assert.Equal("shift_ratio", policy.PolicyName);
        Assert.Equal(expectedAllowedMinutes, policy.GetAllowedAutoMinutes(shiftHours));
    }

    [Fact]
    public void ShiftRatio15PercentPolicy_ApprovesWithin72MinutesOn8HourShift_AndFlagsOverflow()
    {
        var policy = new ShiftRatioTimeBoxPolicy(0.15m);
        var task = new AuxiliaryTask(1, "AUX-CLEAN", "Прибирання", false, 0m, false);

        Assert.Equal("auto_approved", EarnedHoursCalculator.DetermineAuxiliaryStatus(task, 50m, 22m, 8m, policy));
        Assert.Equal("pending_approval", EarnedHoursCalculator.DetermineAuxiliaryStatus(task, 50m, 23m, 8m, policy));
    }
}
