namespace KpiSystem.Domain.Policies;

public sealed record ScanRuleContext(
    Employee Employee,
    Operation Operation,
    Pallet? Pallet,
    decimal DefectQty,
    decimal? RequestedGoodQty,
    string? DefectReasonCode,
    FactoryProfile Profile);

public sealed record ScanRuleDecision(
    bool IsAllowed,
    string? ErrorCode,
    string? ErrorMessage);

public interface IScanRulePolicy
{
    string PolicyName { get; }
    ScanRuleDecision Validate(ScanRuleContext context);
}

public sealed class StandardScanRulePolicy : IScanRulePolicy
{
    public string PolicyName => "standard";

    public ScanRuleDecision Validate(ScanRuleContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (!context.Employee.IsActive)
        {
            return new ScanRuleDecision(false, "EMPLOYEE_INACTIVE", "Employee is not active.");
        }

        if (!context.Operation.IsActive)
        {
            return new ScanRuleDecision(false, "OPERATION_INACTIVE", "Operation is not active.");
        }

        if (context.DefectQty < 0m)
        {
            return new ScanRuleDecision(false, "INVALID_DEFECT_QTY", "Defect quantity cannot be negative.");
        }

        if (context.RequestedGoodQty.HasValue && context.RequestedGoodQty.Value < 0m)
        {
            return new ScanRuleDecision(false, "INVALID_GOOD_QTY", "Good quantity cannot be negative.");
        }

        if (context.Profile.RequireDefectReason &&
            context.DefectQty > 0m &&
            string.IsNullOrWhiteSpace(context.DefectReasonCode))
        {
            return new ScanRuleDecision(false, "DEFECT_REASON_REQUIRED", "Defect reason code is required.");
        }

        return new ScanRuleDecision(true, null, null);
    }
}
