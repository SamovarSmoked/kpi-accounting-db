namespace KpiSystem.Domain.Policies;

public sealed record DefectDispositionDecision(
    bool IsValid,
    string? ErrorCode,
    string? ErrorMessage,
    decimal ScrapQty,
    decimal ReworkQty,
    bool QueueForRework);

public interface IDefectDispositionPolicy
{
    string PolicyName { get; }
    DefectDispositionDecision Evaluate(
        decimal defectQty,
        decimal availableQty,
        bool reworkEnabled,
        bool requireDefectReason,
        string? defectReasonCode);
}

public sealed class ScrapOnlyDefectPolicy : IDefectDispositionPolicy
{
    public string PolicyName => "scrap_only";

    public DefectDispositionDecision Evaluate(
        decimal defectQty,
        decimal availableQty,
        bool reworkEnabled,
        bool requireDefectReason,
        string? defectReasonCode)
    {
        if (defectQty < 0m)
        {
            return new DefectDispositionDecision(false, "INVALID_DEFECT_QTY", "Defect quantity cannot be negative.", 0m, 0m, false);
        }

        if (defectQty > availableQty)
        {
            return new DefectDispositionDecision(false, "DEFECT_QTY_EXCEEDS_AVAILABLE", "Defect quantity exceeds available quantity.", 0m, 0m, false);
        }

        if (requireDefectReason && defectQty > 0m && string.IsNullOrWhiteSpace(defectReasonCode))
        {
            return new DefectDispositionDecision(false, "DEFECT_REASON_REQUIRED", "Defect reason code is required.", 0m, 0m, false);
        }

        return new DefectDispositionDecision(true, null, null, defectQty, 0m, false);
    }
}

public sealed class ReworkQueueDefectPolicy : IDefectDispositionPolicy
{
    public string PolicyName => "rework_queue";

    public DefectDispositionDecision Evaluate(
        decimal defectQty,
        decimal availableQty,
        bool reworkEnabled,
        bool requireDefectReason,
        string? defectReasonCode)
    {
        if (defectQty < 0m)
        {
            return new DefectDispositionDecision(false, "INVALID_DEFECT_QTY", "Defect quantity cannot be negative.", 0m, 0m, false);
        }

        if (defectQty > availableQty)
        {
            return new DefectDispositionDecision(false, "DEFECT_QTY_EXCEEDS_AVAILABLE", "Defect quantity exceeds available quantity.", 0m, 0m, false);
        }

        if (requireDefectReason && defectQty > 0m && string.IsNullOrWhiteSpace(defectReasonCode))
        {
            return new DefectDispositionDecision(false, "DEFECT_REASON_REQUIRED", "Defect reason code is required.", 0m, 0m, false);
        }

        if (reworkEnabled && defectQty > 0m)
        {
            return new DefectDispositionDecision(true, null, null, 0m, defectQty, true);
        }

        return new DefectDispositionDecision(true, null, null, defectQty, 0m, false);
    }
}
