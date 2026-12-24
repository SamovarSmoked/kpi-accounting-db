using KpiSystem.Domain.Policies;

namespace KpiSystem.Domain;

public sealed record KpiMultiplierPolicy(
    decimal MinMultiplier = 0.80m,
    decimal BaseMultiplier = 1.00m,
    decimal MaxMultiplier = 1.40m,
    decimal StandardShiftHours = 8.00m)
{
    public decimal CalculateMultiplier(decimal shiftEfficiency, decimal qualityFactor)
    {
        var rawScore = shiftEfficiency * qualityFactor;
        if (rawScore <= 0m)
        {
            return MinMultiplier;
        }

        return Math.Round(Math.Clamp(rawScore, MinMultiplier, MaxMultiplier), 4);
    }
}

public interface IAuxiliaryTimeBoxPolicy
{
    string PolicyName { get; }
    decimal GetAllowedAutoMinutes(decimal shiftDurationHours);
}

public sealed class ShiftRatioTimeBoxPolicy : IAuxiliaryTimeBoxPolicy
{
    private readonly decimal _allowedRatio;

    public ShiftRatioTimeBoxPolicy(decimal allowedRatio = 0.15m)
    {
        if (allowedRatio < 0m || allowedRatio > 1m)
        {
            throw new ArgumentOutOfRangeException(nameof(allowedRatio));
        }

        _allowedRatio = allowedRatio;
    }

    public string PolicyName => "shift_ratio";

    public decimal GetAllowedAutoMinutes(decimal shiftDurationHours)
    {
        if (shiftDurationHours <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(shiftDurationHours));
        }

        return Math.Round(shiftDurationHours * 60m * _allowedRatio, 2);
    }
}

public sealed class FixedMinutesTimeBoxPolicy : IAuxiliaryTimeBoxPolicy
{
    private readonly decimal _maxAutoMinutes;

    public FixedMinutesTimeBoxPolicy(decimal maxAutoMinutes = 60m)
    {
        if (maxAutoMinutes < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(maxAutoMinutes));
        }

        _maxAutoMinutes = maxAutoMinutes;
    }

    public string PolicyName => "fixed_minutes";

    public decimal GetAllowedAutoMinutes(decimal shiftDurationHours)
    {
        if (shiftDurationHours <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(shiftDurationHours));
        }

        return _maxAutoMinutes;
    }
}

public static class EarnedHoursCalculator
{
    public static decimal CalculateElapsedShiftHours(
        DateTimeOffset shiftStartedAt,
        DateTimeOffset nowUtc,
        decimal standardShiftHours = 8.00m)
    {
        if (standardShiftHours <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(standardShiftHours));
        }

        var elapsed = (decimal)(nowUtc - shiftStartedAt).TotalHours;
        var minHours = Math.Min(1m, standardShiftHours);
        return Math.Round(Math.Clamp(elapsed, minHours, standardShiftHours), 4);
    }

    public static string DetermineAuxiliaryStatus(
        AuxiliaryTask task,
        decimal existingUsedMinutes,
        decimal newDurationMinutes,
        decimal shiftDurationHours,
        IAuxiliaryTimeBoxPolicy timeBoxPolicy)
    {
        ArgumentNullException.ThrowIfNull(task);
        ArgumentNullException.ThrowIfNull(timeBoxPolicy);

        if (existingUsedMinutes < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(existingUsedMinutes));
        }

        if (newDurationMinutes < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(newDurationMinutes));
        }

        if (task.RequiresApproval)
        {
            return "pending_approval";
        }

        var allowedMinutes = timeBoxPolicy.GetAllowedAutoMinutes(shiftDurationHours);
        return existingUsedMinutes + newDurationMinutes > allowedMinutes
            ? "pending_approval"
            : "auto_approved";
    }

    public static ShiftKpiSummary CalculateShiftSummary(
        int employeeId,
        decimal shiftElapsedHours,
        IEnumerable<OperationWorkEntry> operationEntries,
        IEnumerable<AuxiliaryWorkLog> auxiliaryLogs,
        KpiMultiplierPolicy? policy = null) =>
        CalculateShiftSummary(
            employeeId,
            shiftElapsedHours,
            operationEntries,
            auxiliaryLogs,
            policy,
            payPolicy: null,
            systemicDowntimeHours: 0m);

    public static ShiftKpiSummary CalculateShiftSummary(
        int employeeId,
        decimal shiftElapsedHours,
        IEnumerable<OperationWorkEntry> operationEntries,
        IEnumerable<AuxiliaryWorkLog> auxiliaryLogs,
        KpiMultiplierPolicy? policy,
        IKpiPayPolicy? payPolicy,
        decimal systemicDowntimeHours = 0m)
    {
        ArgumentNullException.ThrowIfNull(operationEntries);
        ArgumentNullException.ThrowIfNull(auxiliaryLogs);

        if (shiftElapsedHours <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(shiftElapsedHours));
        }

        if (systemicDowntimeHours < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(systemicDowntimeHours));
        }

        var effectivePolicy = policy ?? new KpiMultiplierPolicy();

        decimal earnedHours = 0m;
        decimal weightedEarnedHours = 0m;
        decimal totalGoodQty = 0m;
        decimal totalDefectQty = 0m;

        foreach (var entry in operationEntries)
        {
            if (entry.Operation.NormPerHour <= 0m)
            {
                throw new ArgumentOutOfRangeException(nameof(operationEntries));
            }

            var operationEarnedHours = entry.Stats.GoodQty / entry.Operation.NormPerHour;
            earnedHours += operationEarnedHours;
            weightedEarnedHours += operationEarnedHours * entry.Operation.KpiWeight;
            totalGoodQty += entry.Stats.GoodQty;
            totalDefectQty += entry.Stats.DefectQty;
        }

        decimal approvedAuxMinutes = 0m;
        decimal pendingAuxMinutes = 0m;

        foreach (var log in auxiliaryLogs)
        {
            if (string.Equals(log.Status, "auto_approved", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(log.Status, "approved", StringComparison.OrdinalIgnoreCase))
            {
                approvedAuxMinutes += log.DurationMinutes;
            }
            else if (string.Equals(log.Status, "pending_approval", StringComparison.OrdinalIgnoreCase))
            {
                pendingAuxMinutes += log.DurationMinutes;
            }
        }

        var roundedShiftHours = Math.Round(shiftElapsedHours, 4);
        var rawApprovedAuxHours = Math.Round(approvedAuxMinutes / 60m, 4) + Math.Round(systemicDowntimeHours, 4);
        var approvedAuxHours = Math.Min(roundedShiftHours, rawApprovedAuxHours);
        var pendingAuxHours = Math.Round(pendingAuxMinutes / 60m, 4);
        var productionHours = Math.Max(0m, Math.Round(roundedShiftHours - approvedAuxHours, 4));
        var totalQty = totalGoodQty + totalDefectQty;
        var qualityFactor = totalQty > 0m ? Math.Round(totalGoodQty / totalQty, 4) : 1m;
        var roundedEarnedHours = Math.Round(earnedHours, 4);
        var roundedWeightedEarnedHours = Math.Round(weightedEarnedHours, 4);
        var efficiencyHours = productionHours > 0m ? Math.Max(0.25m, productionHours) : 0m;
        var shiftEfficiency = efficiencyHours > 0m ? Math.Round(roundedEarnedHours / efficiencyHours, 4) : 0m;
        var kpiMultiplier = productionHours == 0m
            ? effectivePolicy.BaseMultiplier
            : totalQty > 0m
                ? payPolicy is not null
                    ? payPolicy.CalculateMultiplier(shiftEfficiency, qualityFactor)
                    : effectivePolicy.CalculateMultiplier(shiftEfficiency, qualityFactor)
                : effectivePolicy.MinMultiplier;

        return new ShiftKpiSummary(
            employeeId,
            roundedShiftHours,
            productionHours,
            approvedAuxHours,
            pendingAuxHours,
            roundedEarnedHours,
            roundedWeightedEarnedHours,
            totalGoodQty,
            totalDefectQty,
            qualityFactor,
            shiftEfficiency,
            kpiMultiplier);
    }

    public static decimal CalculateShiftPay(ShiftKpiSummary summary, decimal baseHourlyRate)
    {
        ArgumentNullException.ThrowIfNull(summary);

        if (baseHourlyRate < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(baseHourlyRate));
        }

        var auxiliaryPay = summary.ApprovedAuxiliaryHours * baseHourlyRate;
        var productionPay = summary.ProductionHours * baseHourlyRate * summary.KpiMultiplier;
        return Math.Round(auxiliaryPay + productionPay, 2);
    }

    public static decimal CalculateShiftPay(ShiftKpiSummary summary, decimal baseHourlyRate, IKpiPayPolicy? payPolicy) =>
        payPolicy is not null
            ? payPolicy.CalculateShiftPay(summary, baseHourlyRate)
            : CalculateShiftPay(summary, baseHourlyRate);
}
