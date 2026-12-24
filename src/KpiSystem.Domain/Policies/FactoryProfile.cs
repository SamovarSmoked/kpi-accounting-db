namespace KpiSystem.Domain.Policies;

public sealed record FactoryProfile(
    string PresetName,
    string PayPolicy,
    string ShiftTimePolicy,
    string DefectPolicy,
    string PalletFlowPolicy,
    string ScanRulePolicy,
    bool EnableRework,
    bool AllowPartialPalletScans,
    bool RequireDefectReason,
    bool EnablePersonalCheckIn,
    bool EnableShopDowntime,
    bool EnableScanReversal);

public static class FactoryPresets
{
    public static FactoryProfile StandardConveyor { get; } = new(
        PresetName: "StandardConveyor",
        PayPolicy: "standard",
        ShiftTimePolicy: "global_shift",
        DefectPolicy: "scrap_only",
        PalletFlowPolicy: "single_scan",
        ScanRulePolicy: "standard",
        EnableRework: false,
        AllowPartialPalletScans: false,
        RequireDefectReason: false,
        EnablePersonalCheckIn: false,
        EnableShopDowntime: true,
        EnableScanReversal: true);

    public static FactoryProfile LongBatchAssembly { get; } = new(
        PresetName: "LongBatchAssembly",
        PayPolicy: "standard",
        ShiftTimePolicy: "personal_attendance",
        DefectPolicy: "rework_queue",
        PalletFlowPolicy: "partial_batch",
        ScanRulePolicy: "standard",
        EnableRework: true,
        AllowPartialPalletScans: true,
        RequireDefectReason: false,
        EnablePersonalCheckIn: true,
        EnableShopDowntime: true,
        EnableScanReversal: true);

    public static FactoryProfile SerializedQc { get; } = new(
        PresetName: "SerializedQc",
        PayPolicy: "progressive_tier",
        ShiftTimePolicy: "global_shift",
        DefectPolicy: "rework_queue",
        PalletFlowPolicy: "single_scan",
        ScanRulePolicy: "standard",
        EnableRework: true,
        AllowPartialPalletScans: false,
        RequireDefectReason: true,
        EnablePersonalCheckIn: false,
        EnableShopDowntime: true,
        EnableScanReversal: true);

    public static FactoryProfile ResolvePreset(string? presetName)
    {
        if (string.IsNullOrWhiteSpace(presetName))
        {
            return StandardConveyor;
        }

        return presetName.Trim().ToLowerInvariant() switch
        {
            "standardconveyor" => StandardConveyor,
            "longbatchassembly" => LongBatchAssembly,
            "serializedqc" => SerializedQc,
            _ => StandardConveyor
        };
    }
}
