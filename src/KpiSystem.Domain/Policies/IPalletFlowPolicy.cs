namespace KpiSystem.Domain.Policies;

public sealed record PalletFlowDecision(
    bool IsValid,
    string? ErrorCode,
    string? ErrorMessage,
    decimal GoodQty,
    decimal RemainingQty,
    bool CompletesStage);

public interface IPalletFlowPolicy
{
    string PolicyName { get; }
    PalletFlowDecision Evaluate(
        Pallet pallet,
        decimal availableQty,
        decimal defectQty,
        decimal? requestedGoodQty,
        bool allowPartialCompletion);
}

public sealed class SingleScanPalletFlowPolicy : IPalletFlowPolicy
{
    public string PolicyName => "single_scan";

    public PalletFlowDecision Evaluate(
        Pallet pallet,
        decimal availableQty,
        decimal defectQty,
        decimal? requestedGoodQty,
        bool allowPartialCompletion)
    {
        ArgumentNullException.ThrowIfNull(pallet);

        if (defectQty < 0m)
        {
            return new PalletFlowDecision(false, "INVALID_DEFECT_QTY", "Defect quantity cannot be negative.", 0m, 0m, false);
        }

        if (defectQty > availableQty)
        {
            return new PalletFlowDecision(false, "DEFECT_QTY_EXCEEDS_AVAILABLE", "Defect quantity exceeds available quantity.", 0m, 0m, false);
        }

        var goodQty = requestedGoodQty ?? (availableQty - defectQty);
        if (goodQty < 0m)
        {
            return new PalletFlowDecision(false, "INVALID_GOOD_QTY", "Good quantity cannot be negative.", 0m, 0m, false);
        }

        if (goodQty + defectQty > availableQty)
        {
            return new PalletFlowDecision(false, "QTY_EXCEEDS_AVAILABLE", "Combined good and defect quantity exceeds available quantity.", 0m, 0m, false);
        }

        return new PalletFlowDecision(true, null, null, goodQty, 0m, true);
    }
}

public sealed class PartialBatchPalletFlowPolicy : IPalletFlowPolicy
{
    public string PolicyName => "partial_batch";

    public PalletFlowDecision Evaluate(
        Pallet pallet,
        decimal availableQty,
        decimal defectQty,
        decimal? requestedGoodQty,
        bool allowPartialCompletion)
    {
        ArgumentNullException.ThrowIfNull(pallet);

        if (defectQty < 0m)
        {
            return new PalletFlowDecision(false, "INVALID_DEFECT_QTY", "Defect quantity cannot be negative.", 0m, 0m, false);
        }

        if (defectQty > availableQty)
        {
            return new PalletFlowDecision(false, "DEFECT_QTY_EXCEEDS_AVAILABLE", "Defect quantity exceeds available quantity.", 0m, 0m, false);
        }

        var goodQty = requestedGoodQty ?? (availableQty - defectQty);
        if (goodQty < 0m)
        {
            return new PalletFlowDecision(false, "INVALID_GOOD_QTY", "Good quantity cannot be negative.", 0m, 0m, false);
        }

        if (goodQty + defectQty > availableQty)
        {
            return new PalletFlowDecision(false, "QTY_EXCEEDS_AVAILABLE", "Combined good and defect quantity exceeds available quantity.", 0m, 0m, false);
        }

        if (allowPartialCompletion && requestedGoodQty.HasValue && goodQty + defectQty < availableQty)
        {
            var remainingQty = availableQty - (goodQty + defectQty);
            return new PalletFlowDecision(true, null, null, goodQty, remainingQty, false);
        }

        return new PalletFlowDecision(true, null, null, goodQty, 0m, true);
    }
}
