namespace KpiSystem.Domain;

public sealed record ProductRouteValidationResult(bool IsValid, string? ErrorMessage);

public static class ProductRouteValidator
{
    public static ProductRouteValidationResult Validate(
        IReadOnlyList<(int OperationId, int StepOrder)> routeSteps,
        IReadOnlyDictionary<int, Operation> operationsById)
    {
        ArgumentNullException.ThrowIfNull(routeSteps);
        ArgumentNullException.ThrowIfNull(operationsById);

        if (routeSteps.Count == 0)
        {
            return new ProductRouteValidationResult(true, null);
        }

        var seenOperationIds = new HashSet<int>();
        var seenStepOrders = new HashSet<int>();

        foreach (var (operationId, stepOrder) in routeSteps)
        {
            if (stepOrder <= 0)
            {
                return new ProductRouteValidationResult(false, "Порядковий номер кроку маршруту має бути більшим за 0.");
            }

            if (!seenStepOrders.Add(stepOrder))
            {
                return new ProductRouteValidationResult(false, $"Порядковий номер кроку {stepOrder} дублюється в маршруті.");
            }

            if (!seenOperationIds.Add(operationId))
            {
                return new ProductRouteValidationResult(false, $"Операція #{operationId} дублюється в маршруті.");
            }

            if (!operationsById.TryGetValue(operationId, out var operation) || !operation.IsActive)
            {
                return new ProductRouteValidationResult(false, $"Операцію #{operationId} не знайдено або вона неактивна.");
            }
        }

        var ordered = routeSteps
            .OrderBy(step => step.StepOrder)
            .Select(step => operationsById[step.OperationId])
            .ToList();

        var packingSeen = false;
        for (var index = 0; index < ordered.Count; index++)
        {
            var operation = ordered[index];
            if (operation.IsPacking)
            {
                packingSeen = true;
            }

            if (operation.IsFinalSale)
            {
                if (index != ordered.Count - 1)
                {
                    return new ProductRouteValidationResult(false, $"Фінальна операція продажу ({operation.Code}) має бути останнім кроком маршруту.");
                }

                if (!packingSeen)
                {
                    return new ProductRouteValidationResult(false, $"Перед фінальною операцією продажу ({operation.Code}) у маршруті має бути операція пакування.");
                }
            }
        }

        return new ProductRouteValidationResult(true, null);
    }
}
