namespace KpiSystem.Domain.Policies;

public interface IKpiPayPolicy
{
    string PolicyName { get; }
    decimal CalculateMultiplier(decimal shiftEfficiency, decimal qualityFactor);
    decimal CalculateShiftPay(ShiftKpiSummary summary, decimal baseHourlyRate);
}

public sealed class StandardEarnedHoursPayPolicy : IKpiPayPolicy
{
    private readonly KpiMultiplierPolicy _multiplierPolicy;

    public StandardEarnedHoursPayPolicy(KpiMultiplierPolicy? multiplierPolicy = null)
    {
        _multiplierPolicy = multiplierPolicy ?? new KpiMultiplierPolicy();
    }

    public string PolicyName => "standard";

    public decimal CalculateMultiplier(decimal shiftEfficiency, decimal qualityFactor) =>
        _multiplierPolicy.CalculateMultiplier(shiftEfficiency, qualityFactor);

    public decimal CalculateShiftPay(ShiftKpiSummary summary, decimal baseHourlyRate)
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
}

public sealed class ProgressiveTierPayPolicy : IKpiPayPolicy
{
    private readonly KpiMultiplierPolicy _multiplierPolicy;

    public ProgressiveTierPayPolicy(KpiMultiplierPolicy? multiplierPolicy = null)
    {
        _multiplierPolicy = multiplierPolicy ?? new KpiMultiplierPolicy();
    }

    public string PolicyName => "progressive_tier";

    public decimal CalculateMultiplier(decimal shiftEfficiency, decimal qualityFactor)
    {
        if (shiftEfficiency * qualityFactor <= 0m)
        {
            return _multiplierPolicy.MinMultiplier;
        }

        var tierBase = shiftEfficiency switch
        {
            < 0.85m => 0.80m,
            < 1.00m => 1.00m,
            < 1.20m => 1.15m,
            _ => 1.35m
        };

        var weightedMultiplier = tierBase * qualityFactor;
        return Math.Round(
            Math.Clamp(weightedMultiplier, _multiplierPolicy.MinMultiplier, _multiplierPolicy.MaxMultiplier),
            4);
    }

    public decimal CalculateShiftPay(ShiftKpiSummary summary, decimal baseHourlyRate)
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
}
