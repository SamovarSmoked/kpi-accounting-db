using KpiSystem.Domain;

namespace KpiSystem.UnitTests;

public sealed class ProductRouteValidatorTests
{
    private static Dictionary<int, Operation> CreateSampleOperations()
    {
        return new Dictionary<int, Operation>
        {
            [1] = new Operation(1, "OP-PCB", "Монтаж плати", 10, 20m, 1.3m),
            [2] = new Operation(2, "OP-COOL", "Охолодження", 20, 25m, 1.1m),
            [3] = new Operation(3, "OP-PACK", "Пакування", 40, 40m, 1.0m, IsPacking: true),
            [4] = new Operation(4, "OP-SOLD", "Продано", 50, 60m, 1.0m, IsFinalSale: true),
            [5] = new Operation(5, "OP-OLD", "Архівна операція", 60, 10m, 1.0m, IsActive: false)
        };
    }

    [Fact]
    public void Validate_AllowsEmptyRoute_ForDefaultFallback()
    {
        var result = ProductRouteValidator.Validate([], CreateSampleOperations());
        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_AcceptsValidCustomRoute()
    {
        var steps = new List<(int, int)> { (1, 10), (3, 20), (4, 30) };
        var result = ProductRouteValidator.Validate(steps, CreateSampleOperations());
        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_RejectsDuplicateOperation()
    {
        var steps = new List<(int, int)> { (1, 10), (1, 20) };
        var result = ProductRouteValidator.Validate(steps, CreateSampleOperations());
        Assert.False(result.IsValid);
    }

    [Fact]
    public void Validate_RejectsDuplicateOrNonPositiveStepOrder()
    {
        var duplicate = ProductRouteValidator.Validate([(1, 10), (2, 10)], CreateSampleOperations());
        Assert.False(duplicate.IsValid);

        var nonPositive = ProductRouteValidator.Validate([(1, 0), (2, 10)], CreateSampleOperations());
        Assert.False(nonPositive.IsValid);
    }

    [Fact]
    public void Validate_RejectsMissingOrInactiveOperation()
    {
        var missing = ProductRouteValidator.Validate([(99, 10)], CreateSampleOperations());
        Assert.False(missing.IsValid);

        var inactive = ProductRouteValidator.Validate([(5, 10)], CreateSampleOperations());
        Assert.False(inactive.IsValid);
    }

    [Fact]
    public void Validate_RejectsFinalSaleNotLast_OrWithoutPacking()
    {
        var notLast = ProductRouteValidator.Validate([(1, 10), (3, 20), (4, 30), (2, 40)], CreateSampleOperations());
        Assert.False(notLast.IsValid);

        var noPacking = ProductRouteValidator.Validate([(1, 10), (4, 20)], CreateSampleOperations());
        Assert.False(noPacking.IsValid);
    }
}
