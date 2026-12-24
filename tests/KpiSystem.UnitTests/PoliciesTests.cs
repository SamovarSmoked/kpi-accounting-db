using KpiSystem.Domain;
using KpiSystem.Domain.Policies;

namespace KpiSystem.UnitTests;

public sealed class PoliciesTests
{
    [Fact]
    public void FactoryPresets_ContainsExpectedConfigurationsAndResolveFallback()
    {
        var standard = FactoryPresets.StandardConveyor;
        Assert.Equal("StandardConveyor", standard.PresetName);
        Assert.Equal("standard", standard.PayPolicy);
        Assert.Equal("global_shift", standard.ShiftTimePolicy);
        Assert.Equal("scrap_only", standard.DefectPolicy);
        Assert.Equal("single_scan", standard.PalletFlowPolicy);
        Assert.Equal("standard", standard.ScanRulePolicy);
        Assert.False(standard.EnableRework);
        Assert.False(standard.AllowPartialPalletScans);
        Assert.False(standard.RequireDefectReason);
        Assert.False(standard.EnablePersonalCheckIn);
        Assert.True(standard.EnableShopDowntime);
        Assert.True(standard.EnableScanReversal);

        var longBatch = FactoryPresets.LongBatchAssembly;
        Assert.Equal("LongBatchAssembly", longBatch.PresetName);
        Assert.Equal("standard", longBatch.PayPolicy);
        Assert.Equal("personal_attendance", longBatch.ShiftTimePolicy);
        Assert.Equal("rework_queue", longBatch.DefectPolicy);
        Assert.Equal("partial_batch", longBatch.PalletFlowPolicy);
        Assert.Equal("standard", longBatch.ScanRulePolicy);
        Assert.True(longBatch.EnableRework);
        Assert.True(longBatch.AllowPartialPalletScans);
        Assert.False(longBatch.RequireDefectReason);
        Assert.True(longBatch.EnablePersonalCheckIn);
        Assert.True(longBatch.EnableShopDowntime);
        Assert.True(longBatch.EnableScanReversal);

        var serializedQc = FactoryPresets.SerializedQc;
        Assert.Equal("SerializedQc", serializedQc.PresetName);
        Assert.Equal("progressive_tier", serializedQc.PayPolicy);
        Assert.Equal("global_shift", serializedQc.ShiftTimePolicy);
        Assert.Equal("rework_queue", serializedQc.DefectPolicy);
        Assert.Equal("single_scan", serializedQc.PalletFlowPolicy);
        Assert.Equal("standard", serializedQc.ScanRulePolicy);
        Assert.True(serializedQc.EnableRework);
        Assert.False(serializedQc.AllowPartialPalletScans);
        Assert.True(serializedQc.RequireDefectReason);
        Assert.False(serializedQc.EnablePersonalCheckIn);
        Assert.True(serializedQc.EnableShopDowntime);
        Assert.True(serializedQc.EnableScanReversal);

        Assert.Equal(standard, FactoryPresets.ResolvePreset(null));
        Assert.Equal(standard, FactoryPresets.ResolvePreset("   "));
        Assert.Equal(standard, FactoryPresets.ResolvePreset("unknown_preset"));
        Assert.Equal(standard, FactoryPresets.ResolvePreset("standardconveyor"));
        Assert.Equal(longBatch, FactoryPresets.ResolvePreset("LONGBATCHASSEMBLY"));
        Assert.Equal(serializedQc, FactoryPresets.ResolvePreset("  SerializedQc  "));
    }

    [Fact]
    public void FactoryPolicyRegistry_ResolvesBuiltInsAndThrowsOnUnknownKeys()
    {
        var registry = new FactoryPolicyRegistry();

        Assert.IsType<StandardEarnedHoursPayPolicy>(registry.ResolvePayPolicy("standard"));
        Assert.IsType<ProgressiveTierPayPolicy>(registry.ResolvePayPolicy("PROGRESSIVE_TIER"));
        Assert.IsType<GlobalShiftTimePolicy>(registry.ResolveShiftTimePolicy("global_shift"));
        Assert.IsType<PersonalAttendanceShiftTimePolicy>(registry.ResolveShiftTimePolicy("Personal_Attendance"));
        Assert.IsType<ScrapOnlyDefectPolicy>(registry.ResolveDefectPolicy("scrap_only"));
        Assert.IsType<ReworkQueueDefectPolicy>(registry.ResolveDefectPolicy("REWORK_QUEUE"));
        Assert.IsType<SingleScanPalletFlowPolicy>(registry.ResolvePalletFlowPolicy("single_scan"));
        Assert.IsType<PartialBatchPalletFlowPolicy>(registry.ResolvePalletFlowPolicy("PARTIAL_BATCH"));
        Assert.IsType<StandardScanRulePolicy>(registry.ResolveScanRulePolicy("standard"));

        var payEx = Assert.Throws<InvalidOperationException>(() => registry.ResolvePayPolicy("missing"));
        Assert.Contains("standard", payEx.Message);
        Assert.Contains("progressive_tier", payEx.Message);

        var shiftEx = Assert.Throws<InvalidOperationException>(() => registry.ResolveShiftTimePolicy("missing"));
        Assert.Contains("global_shift", shiftEx.Message);

        var defectEx = Assert.Throws<InvalidOperationException>(() => registry.ResolveDefectPolicy("missing"));
        Assert.Contains("scrap_only", defectEx.Message);

        var palletEx = Assert.Throws<InvalidOperationException>(() => registry.ResolvePalletFlowPolicy("missing"));
        Assert.Contains("single_scan", palletEx.Message);

        var scanEx = Assert.Throws<InvalidOperationException>(() => registry.ResolveScanRulePolicy("missing"));
        Assert.Contains("standard", scanEx.Message);
    }

    [Fact]
    public void PayPolicies_StandardAndProgressiveTiersAndShiftPay()
    {
        var multiplierPolicy = new KpiMultiplierPolicy(0.80m, 1.00m, 1.40m, 8.00m);
        var standard = new StandardEarnedHoursPayPolicy(multiplierPolicy);
        var progressive = new ProgressiveTierPayPolicy(multiplierPolicy);

        Assert.Equal("standard", standard.PolicyName);
        Assert.Equal("progressive_tier", progressive.PolicyName);

        Assert.Equal(1.1000m, standard.CalculateMultiplier(1.10m, 1.00m));
        Assert.Equal(0.8000m, standard.CalculateMultiplier(0m, 1.00m));
        Assert.Equal(1.4000m, standard.CalculateMultiplier(2.00m, 1.00m));

        Assert.Equal(0.8000m, progressive.CalculateMultiplier(0m, 1.00m));
        Assert.Equal(0.8000m, progressive.CalculateMultiplier(1.10m, 0m));
        Assert.Equal(0.8000m, progressive.CalculateMultiplier(0.70m, 1.00m));
        Assert.Equal(0.8000m, progressive.CalculateMultiplier(0.84m, 1.00m));
        Assert.Equal(1.0000m, progressive.CalculateMultiplier(0.85m, 1.00m));
        Assert.Equal(1.0000m, progressive.CalculateMultiplier(0.99m, 1.00m));
        Assert.Equal(1.1500m, progressive.CalculateMultiplier(1.00m, 1.00m));
        Assert.Equal(1.1500m, progressive.CalculateMultiplier(1.19m, 1.00m));
        Assert.Equal(1.3500m, progressive.CalculateMultiplier(1.20m, 1.00m));
        Assert.Equal(1.3500m, progressive.CalculateMultiplier(1.80m, 1.00m));
        Assert.Equal(1.2150m, progressive.CalculateMultiplier(1.25m, 0.90m));
        Assert.Equal(0.8000m, progressive.CalculateMultiplier(0.90m, 0.50m));

        var summary = new ShiftKpiSummary(1, 8m, 6m, 2m, 0m, 7m, 7m, 70m, 0m, 1m, 1.1667m, 1.1500m);
        Assert.Equal(1780.00m, standard.CalculateShiftPay(summary, 200m));
        Assert.Equal(1780.00m, progressive.CalculateShiftPay(summary, 200m));
    }

    [Fact]
    public void ShiftTimePolicies_GlobalVsPersonalAttendance()
    {
        var start = new DateTimeOffset(2026, 12, 24, 8, 0, 0, TimeSpan.Zero);
        var shift = new Shift(1, 1, "Day", start, null, true);

        var globalPolicy = new GlobalShiftTimePolicy();
        var personalPolicy = new PersonalAttendanceShiftTimePolicy();

        Assert.Equal("global_shift", globalPolicy.PolicyName);
        Assert.Equal("personal_attendance", personalPolicy.PolicyName);

        Assert.Equal(8.0000m, globalPolicy.CalculateShiftHours(shift, start.AddHours(10), 8m, start.AddHours(4), null));

        Assert.Equal(4.0000m, personalPolicy.CalculateShiftHours(shift, start.AddHours(8), 8m, start.AddHours(4), null));
        Assert.Equal(10.0000m, personalPolicy.CalculateShiftHours(shift, start.AddHours(12), 8m, start, start.AddHours(10)));
        Assert.Equal(16.0000m, personalPolicy.CalculateShiftHours(shift, start.AddHours(20), 8m, start, null));
        Assert.Equal(0.2500m, personalPolicy.CalculateShiftHours(shift, start.AddMinutes(5), 8m, start, null));
        Assert.Equal(5.5000m, personalPolicy.CalculateShiftHours(shift, start.AddHours(5.5), 8m, null, null));
    }

    [Fact]
    public void DefectDispositionPolicies_ScrapOnlyVsReworkQueue()
    {
        var scrapOnly = new ScrapOnlyDefectPolicy();
        var reworkQueue = new ReworkQueueDefectPolicy();

        Assert.Equal("scrap_only", scrapOnly.PolicyName);
        Assert.Equal("rework_queue", reworkQueue.PolicyName);

        var scrapDecision = scrapOnly.Evaluate(3m, 10m, reworkEnabled: true, requireDefectReason: false, defectReasonCode: null);
        Assert.True(scrapDecision.IsValid);
        Assert.Equal(3m, scrapDecision.ScrapQty);
        Assert.Equal(0m, scrapDecision.ReworkQty);
        Assert.False(scrapDecision.QueueForRework);

        var scrapMissingReason = scrapOnly.Evaluate(2m, 10m, reworkEnabled: false, requireDefectReason: true, defectReasonCode: " ");
        Assert.False(scrapMissingReason.IsValid);
        Assert.Equal("DEFECT_REASON_REQUIRED", scrapMissingReason.ErrorCode);

        var scrapNegative = scrapOnly.Evaluate(-1m, 10m, false, false, null);
        Assert.False(scrapNegative.IsValid);
        Assert.Equal("INVALID_DEFECT_QTY", scrapNegative.ErrorCode);

        var scrapOverflow = scrapOnly.Evaluate(11m, 10m, false, false, null);
        Assert.False(scrapOverflow.IsValid);
        Assert.Equal("DEFECT_QTY_EXCEEDS_AVAILABLE", scrapOverflow.ErrorCode);

        var reworkDecision = reworkQueue.Evaluate(4m, 10m, reworkEnabled: true, requireDefectReason: true, defectReasonCode: "SOLDER");
        Assert.True(reworkDecision.IsValid);
        Assert.Equal(0m, reworkDecision.ScrapQty);
        Assert.Equal(4m, reworkDecision.ReworkQty);
        Assert.True(reworkDecision.QueueForRework);

        var reworkDisabledDecision = reworkQueue.Evaluate(4m, 10m, reworkEnabled: false, requireDefectReason: false, defectReasonCode: null);
        Assert.True(reworkDisabledDecision.IsValid);
        Assert.Equal(4m, reworkDisabledDecision.ScrapQty);
        Assert.Equal(0m, reworkDisabledDecision.ReworkQty);
        Assert.False(reworkDisabledDecision.QueueForRework);

        var reworkMissingReason = reworkQueue.Evaluate(2m, 10m, reworkEnabled: true, requireDefectReason: true, defectReasonCode: null);
        Assert.False(reworkMissingReason.IsValid);
        Assert.Equal("DEFECT_REASON_REQUIRED", reworkMissingReason.ErrorCode);

        var reworkZeroDefectNoReason = reworkQueue.Evaluate(0m, 10m, reworkEnabled: true, requireDefectReason: true, defectReasonCode: null);
        Assert.True(reworkZeroDefectNoReason.IsValid);
        Assert.Equal(0m, reworkZeroDefectNoReason.ScrapQty);
        Assert.Equal(0m, reworkZeroDefectNoReason.ReworkQty);
        Assert.False(reworkZeroDefectNoReason.QueueForRework);

        var reworkOverflow = reworkQueue.Evaluate(12m, 10m, true, false, null);
        Assert.False(reworkOverflow.IsValid);
        Assert.Equal("DEFECT_QTY_EXCEEDS_AVAILABLE", reworkOverflow.ErrorCode);
    }

    [Fact]
    public void PalletFlowPolicies_SingleScanVsPartialBatch()
    {
        var pallet = new Pallet(1, "PAL-1", 1, 100m, "in_production");
        var singleScan = new SingleScanPalletFlowPolicy();
        var partialBatch = new PartialBatchPalletFlowPolicy();

        Assert.Equal("single_scan", singleScan.PolicyName);
        Assert.Equal("partial_batch", partialBatch.PolicyName);

        var singleFull = singleScan.Evaluate(pallet, 100m, 5m, null, allowPartialCompletion: true);
        Assert.True(singleFull.IsValid);
        Assert.Equal(95m, singleFull.GoodQty);
        Assert.Equal(0m, singleFull.RemainingQty);
        Assert.True(singleFull.CompletesStage);

        var singleWithRequested = singleScan.Evaluate(pallet, 100m, 5m, 40m, allowPartialCompletion: true);
        Assert.True(singleWithRequested.IsValid);
        Assert.Equal(40m, singleWithRequested.GoodQty);
        Assert.Equal(0m, singleWithRequested.RemainingQty);
        Assert.True(singleWithRequested.CompletesStage);

        var singleInvalidQty = singleScan.Evaluate(pallet, 100m, 10m, 95m, allowPartialCompletion: false);
        Assert.False(singleInvalidQty.IsValid);
        Assert.Equal("QTY_EXCEEDS_AVAILABLE", singleInvalidQty.ErrorCode);

        var partialOpen = partialBatch.Evaluate(pallet, 100m, 5m, 40m, allowPartialCompletion: true);
        Assert.True(partialOpen.IsValid);
        Assert.Equal(40m, partialOpen.GoodQty);
        Assert.Equal(55m, partialOpen.RemainingQty);
        Assert.False(partialOpen.CompletesStage);

        var partialClose = partialBatch.Evaluate(pallet, 100m, 5m, 95m, allowPartialCompletion: true);
        Assert.True(partialClose.IsValid);
        Assert.Equal(95m, partialClose.GoodQty);
        Assert.Equal(0m, partialClose.RemainingQty);
        Assert.True(partialClose.CompletesStage);

        var partialDisabled = partialBatch.Evaluate(pallet, 100m, 5m, 40m, allowPartialCompletion: false);
        Assert.True(partialDisabled.IsValid);
        Assert.Equal(40m, partialDisabled.GoodQty);
        Assert.Equal(0m, partialDisabled.RemainingQty);
        Assert.True(partialDisabled.CompletesStage);

        var negativeGood = partialBatch.Evaluate(pallet, 100m, 0m, -5m, allowPartialCompletion: true);
        Assert.False(negativeGood.IsValid);
        Assert.Equal("INVALID_GOOD_QTY", negativeGood.ErrorCode);

        var negativeDefect = partialBatch.Evaluate(pallet, 100m, -1m, 10m, allowPartialCompletion: true);
        Assert.False(negativeDefect.IsValid);
        Assert.Equal("INVALID_DEFECT_QTY", negativeDefect.ErrorCode);
    }

    [Fact]
    public void StandardScanRulePolicy_ValidatesEmployeeOperationQuantitiesAndDefectReason()
    {
        var policy = new StandardScanRulePolicy();
        var activeEmployee = new Employee(1, "Worker One", "B-001", 1, "Operator", IsActive: true);
        var inactiveEmployee = activeEmployee with { IsActive = false };
        var activeOp = new Operation(1, "OP-1", "Assembly", 1, 10m, 1m, IsActive: true);
        var inactiveOp = activeOp with { IsActive = false };
        var qcProfile = FactoryPresets.SerializedQc;

        Assert.Equal("standard", policy.PolicyName);

        Assert.True(policy.Validate(new ScanRuleContext(activeEmployee, activeOp, null, 2m, 8m, "CRACK", qcProfile)).IsAllowed);

        var inactiveEmpResult = policy.Validate(new ScanRuleContext(inactiveEmployee, activeOp, null, 0m, 10m, null, qcProfile));
        Assert.False(inactiveEmpResult.IsAllowed);
        Assert.Equal("EMPLOYEE_INACTIVE", inactiveEmpResult.ErrorCode);

        var inactiveOpResult = policy.Validate(new ScanRuleContext(activeEmployee, inactiveOp, null, 0m, 10m, null, qcProfile));
        Assert.False(inactiveOpResult.IsAllowed);
        Assert.Equal("OPERATION_INACTIVE", inactiveOpResult.ErrorCode);

        var negativeDefectResult = policy.Validate(new ScanRuleContext(activeEmployee, activeOp, null, -1m, 10m, null, qcProfile));
        Assert.False(negativeDefectResult.IsAllowed);
        Assert.Equal("INVALID_DEFECT_QTY", negativeDefectResult.ErrorCode);

        var negativeGoodResult = policy.Validate(new ScanRuleContext(activeEmployee, activeOp, null, 0m, -2m, null, qcProfile));
        Assert.False(negativeGoodResult.IsAllowed);
        Assert.Equal("INVALID_GOOD_QTY", negativeGoodResult.ErrorCode);

        var missingReasonResult = policy.Validate(new ScanRuleContext(activeEmployee, activeOp, null, 1m, 9m, "", qcProfile));
        Assert.False(missingReasonResult.IsAllowed);
        Assert.Equal("DEFECT_REASON_REQUIRED", missingReasonResult.ErrorCode);

        var optionalReasonResult = policy.Validate(new ScanRuleContext(activeEmployee, activeOp, null, 1m, 9m, "", FactoryPresets.StandardConveyor));
        Assert.True(optionalReasonResult.IsAllowed);
    }

    [Fact]
    public void EarnedHoursCalculator_SystemicDowntimeAndPayPolicyOverloads()
    {
        var now = DateTimeOffset.UtcNow;
        var op = new Operation(1, "OP-1", "Assembly", 1, 10m, 1m);
        var entries = new[] { new OperationWorkEntry(op, new OperationStats(60m, 0m, 3, now)) };
        var multiplierPolicy = new KpiMultiplierPolicy(0.80m, 1.00m, 1.40m, 8.00m);
        var progressivePolicy = new ProgressiveTierPayPolicy(multiplierPolicy);

        var summary = EarnedHoursCalculator.CalculateShiftSummary(
            10,
            8m,
            entries,
            [],
            multiplierPolicy,
            progressivePolicy,
            systemicDowntimeHours: 2m);

        Assert.Equal(2.0000m, summary.ApprovedAuxiliaryHours);
        Assert.Equal(6.0000m, summary.ProductionHours);
        Assert.Equal(6.0000m, summary.EarnedHours);
        Assert.Equal(1.0000m, summary.ShiftEfficiency);
        Assert.Equal(1.1500m, summary.KpiMultiplier);

        var payWithPolicy = EarnedHoursCalculator.CalculateShiftPay(summary, 200m, progressivePolicy);
        var payWithoutPolicy = EarnedHoursCalculator.CalculateShiftPay(summary, 200m, null);
        Assert.Equal(1780.00m, payWithPolicy);
        Assert.Equal(1780.00m, payWithoutPolicy);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            EarnedHoursCalculator.CalculateShiftSummary(10, 8m, entries, [], multiplierPolicy, progressivePolicy, -0.5m));
    }

    [Fact]
    public async Task NoOpDomainEventDispatcher_CompletesSuccessfully()
    {
        IDomainEventDispatcher dispatcher = new NoOpDomainEventDispatcher();
        var domainEvent = new FactoryDomainEvent(
            "scan_recorded",
            DateTimeOffset.UtcNow,
            1,
            new Dictionary<string, object?> { ["palletId"] = 42 });

        await dispatcher.DispatchAsync(domainEvent);
    }
}
