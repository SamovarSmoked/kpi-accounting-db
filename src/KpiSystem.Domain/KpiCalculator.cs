namespace KpiSystem.Domain;

public static class KpiCalculator
{
    public static KpiResult Calculate(OperationStats stats, Operation operation, decimal hoursWorked)
    {
        ArgumentNullException.ThrowIfNull(stats);
        ArgumentNullException.ThrowIfNull(operation);

        if (hoursWorked <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(hoursWorked));
        }

        if (operation.NormPerHour <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(operation));
        }

        var totalQty = stats.GoodQty + stats.DefectQty;
        if (totalQty <= 0m)
        {
            return new KpiResult(0m, 1m, 0m);
        }

        var executionRate = Math.Round(stats.GoodQty / (operation.NormPerHour * hoursWorked), 4);
        var qualityFactor = Math.Round(stats.GoodQty / totalQty, 4);
        var score = Math.Round(executionRate * qualityFactor * operation.KpiWeight * 100m, 2);

        return new KpiResult(executionRate, qualityFactor, score);
    }
}
