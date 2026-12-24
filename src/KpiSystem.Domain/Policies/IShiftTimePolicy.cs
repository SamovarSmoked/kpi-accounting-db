namespace KpiSystem.Domain.Policies;

public interface IShiftTimePolicy
{
    string PolicyName { get; }
    decimal CalculateShiftHours(
        Shift shift,
        DateTimeOffset nowUtc,
        decimal standardShiftHours,
        DateTimeOffset? checkedInAtUtc = null,
        DateTimeOffset? checkedOutAtUtc = null);
}

public sealed class GlobalShiftTimePolicy : IShiftTimePolicy
{
    public string PolicyName => "global_shift";

    public decimal CalculateShiftHours(
        Shift shift,
        DateTimeOffset nowUtc,
        decimal standardShiftHours,
        DateTimeOffset? checkedInAtUtc = null,
        DateTimeOffset? checkedOutAtUtc = null)
    {
        ArgumentNullException.ThrowIfNull(shift);
        return EarnedHoursCalculator.CalculateElapsedShiftHours(shift.StartedAt, nowUtc, standardShiftHours);
    }
}

public sealed class PersonalAttendanceShiftTimePolicy : IShiftTimePolicy
{
    public string PolicyName => "personal_attendance";

    public decimal CalculateShiftHours(
        Shift shift,
        DateTimeOffset nowUtc,
        decimal standardShiftHours,
        DateTimeOffset? checkedInAtUtc = null,
        DateTimeOffset? checkedOutAtUtc = null)
    {
        ArgumentNullException.ThrowIfNull(shift);

        if (standardShiftHours <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(standardShiftHours));
        }

        if (!checkedInAtUtc.HasValue)
        {
            return EarnedHoursCalculator.CalculateElapsedShiftHours(shift.StartedAt, nowUtc, standardShiftHours);
        }

        var end = checkedOutAtUtc ?? nowUtc;
        var elapsed = (decimal)(end - checkedInAtUtc.Value).TotalHours;
        var maxHours = standardShiftHours * 2m;
        var minHours = Math.Min(0.25m, maxHours);
        return Math.Round(Math.Clamp(elapsed, minHours, maxHours), 4);
    }
}
