using KpiSystem.Domain;
using KpiSystem.Domain.Policies;
using KpiSystem.Ingestion;
using KpiSystem.Storage;

namespace KpiSystem.UnitTests;

public sealed class ProductionEdgeCasesTests
{
    [Fact]
    public async Task ShiftBoardCache_ConcurrentScansAndSnapshots_PreserveExactDecimalSumsAndCounts()
    {
        var cache = new ShiftBoardCache(1);
        const int workerTaskCount = 16;
        const int scansPerWorkerTask = 250;
        var workerIds = new[] { 10, 20, 30, 40 };
        var operationIds = new[] { 1, 2, 3 };
        var baseTime = new DateTimeOffset(2026, 12, 24, 8, 0, 0, TimeSpan.Zero);
        var errors = new System.Collections.Concurrent.ConcurrentBag<Exception>();
        using var stopReaders = new CancellationTokenSource();

        var readerTasks = Enumerable.Range(0, 4).Select(_ => Task.Run(() =>
        {
            try
            {
                while (!stopReaders.IsCancellationRequested)
                {
                    var snapshot = cache.GetBoardSnapshot();
                    foreach (var employeeEntry in snapshot)
                    {
                        foreach (var operationEntry in employeeEntry.Value)
                        {
                            Assert.True(operationEntry.Value.GoodQty >= 0m);
                            Assert.True(operationEntry.Value.DefectQty >= 0m);
                            Assert.True(operationEntry.Value.PalletsCount >= 1);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                errors.Add(ex);
            }
        })).ToArray();

        var writerTasks = Enumerable.Range(0, workerTaskCount).Select(taskIndex => Task.Run(() =>
        {
            try
            {
                for (var scanIndex = 0; scanIndex < scansPerWorkerTask; scanIndex += 1)
                {
                    var employeeId = workerIds[(taskIndex + scanIndex) % workerIds.Length];
                    var operationId = operationIds[(taskIndex + scanIndex) % operationIds.Length];
                    var goodQty = scanIndex % 2 == 0 ? 1.25m : 0.75m;
                    var defectQty = scanIndex % 5 == 0 ? 0.25m : 0.00m;
                    var applied = cache.TryApplyScan(
                        1,
                        employeeId,
                        operationId,
                        goodQty,
                        defectQty,
                        baseTime.AddMilliseconds(scanIndex));
                    Assert.NotNull(applied);
                }
            }
            catch (Exception ex)
            {
                errors.Add(ex);
            }
        })).ToArray();

        await Task.WhenAll(writerTasks);
        await stopReaders.CancelAsync();
        await Task.WhenAll(readerTasks);

        Assert.Empty(errors);

        var finalSnapshot = cache.GetBoardSnapshot();
        var totalGood = finalSnapshot.Values
            .SelectMany(operations => operations.Values)
            .Sum(stats => stats.GoodQty);
        var totalDefect = finalSnapshot.Values
            .SelectMany(operations => operations.Values)
            .Sum(stats => stats.DefectQty);
        var totalPallets = finalSnapshot.Values
            .SelectMany(operations => operations.Values)
            .Sum(stats => stats.PalletsCount);

        const int totalScans = workerTaskCount * scansPerWorkerTask;
        const decimal expectedGoodPerTask = 125 * 1.25m + 125 * 0.75m;
        const decimal expectedDefectPerTask = 50 * 0.25m;

        Assert.Equal(workerTaskCount * expectedGoodPerTask, totalGood);
        Assert.Equal(workerTaskCount * expectedDefectPerTask, totalDefect);
        Assert.Equal(totalScans, totalPallets);
    }

    [Fact]
    public async Task ShiftBoardCache_ConcurrentResetAndWarmUp_NeverAllowsStaleShiftPollution()
    {
        var cache = new ShiftBoardCache(1);
        var now = new DateTimeOffset(2026, 12, 24, 9, 0, 0, TimeSpan.Zero);
        const int finalShiftId = 50;
        var warmUpRows = new[]
        {
            new ShiftBoardRow(EmployeeId: 901, OperationId: 7, GoodQty: 12.5m, DefectQty: 0.5m, PalletsCount: 2, LastScanAt: now),
            new ShiftBoardRow(EmployeeId: 902, OperationId: 8, GoodQty: 40.0m, DefectQty: 1.0m, PalletsCount: 4, LastScanAt: now)
        };

        var errors = new System.Collections.Concurrent.ConcurrentBag<Exception>();
        var staleRejectedCount = 0;

        var staleWriterTasks = Enumerable.Range(0, 8).Select(taskIndex => Task.Run(() =>
        {
            try
            {
                for (var iteration = 0; iteration < 500; iteration += 1)
                {
                    var result = cache.TryApplyScan(
                        shiftId: 1,
                        employeeId: 100 + taskIndex,
                        operationId: 1,
                        goodQty: 1.0m,
                        defectQty: 0.25m,
                        scannedAt: now.AddMilliseconds(iteration));

                    if (result is null)
                    {
                        Interlocked.Increment(ref staleRejectedCount);
                    }
                }
            }
            catch (Exception ex)
            {
                errors.Add(ex);
            }
        })).ToArray();

        var lifecycleTask = Task.Run(() =>
        {
            try
            {
                for (var shiftId = 2; shiftId < finalShiftId; shiftId += 1)
                {
                    if (shiftId % 2 == 0)
                    {
                        cache.ResetForShift(shiftId);
                    }
                    else
                    {
                        cache.WarmUp(shiftId, new[]
                        {
                            new ShiftBoardRow(EmployeeId: 500 + shiftId, OperationId: 3, GoodQty: 5.0m, DefectQty: 0m, PalletsCount: 1, LastScanAt: now)
                        });
                    }
                }

                cache.WarmUp(finalShiftId, warmUpRows);
            }
            catch (Exception ex)
            {
                errors.Add(ex);
            }
        });

        await Task.WhenAll(staleWriterTasks.Append(lifecycleTask));

        Assert.Empty(errors);
        Assert.Equal(finalShiftId, cache.ActiveShiftId);
        Assert.True(staleRejectedCount > 0);
        Assert.Null(cache.TryApplyScan(1, 100, 1, 1m, 0m, now.AddMinutes(1)));

        var finalSnapshot = cache.GetBoardSnapshot();
        Assert.Equal(2, finalSnapshot.Count);
        Assert.True(finalSnapshot.ContainsKey(901));
        Assert.True(finalSnapshot.ContainsKey(902));
        Assert.Equal(12.5m, finalSnapshot[901][7].GoodQty);
        Assert.Equal(0.5m, finalSnapshot[901][7].DefectQty);
        Assert.Equal(2, finalSnapshot[901][7].PalletsCount);
        Assert.Equal(40.0m, finalSnapshot[902][8].GoodQty);
        Assert.Equal(1.0m, finalSnapshot[902][8].DefectQty);
        Assert.Equal(4, finalSnapshot[902][8].PalletsCount);
    }

    [Fact]
    public void EarnedHoursCalculator_FractionalQuantities_RoundDecimalsAccurately()
    {
        var now = new DateTimeOffset(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);
        var operation = new Operation(1, "OP-FRAC", "Precision Assembly", 1, NormPerHour: 10m, KpiWeight: 1.25m);
        var entries = new[]
        {
            new OperationWorkEntry(operation, new OperationStats(GoodQty: 12.5m, DefectQty: 0.25m, PalletsCount: 3, LastScanAt: now))
        };
        var multiplierPolicy = new KpiMultiplierPolicy(0.80m, 1.00m, 1.40m, 8.00m);

        var summary = EarnedHoursCalculator.CalculateShiftSummary(
            employeeId: 7,
            shiftElapsedHours: 1.25m,
            operationEntries: entries,
            auxiliaryLogs: [],
            policy: multiplierPolicy);

        Assert.Equal(1.2500m, summary.EarnedHours);
        Assert.Equal(1.5625m, summary.WeightedEarnedHours);
        Assert.Equal(12.5m, summary.TotalGoodQty);
        Assert.Equal(0.25m, summary.TotalDefectQty);
        Assert.Equal(0.9804m, summary.QualityFactor);
        Assert.Equal(1.0000m, summary.ShiftEfficiency);
        Assert.Equal(0.9804m, summary.KpiMultiplier);

        var pay = EarnedHoursCalculator.CalculateShiftPay(summary, 200m);
        Assert.Equal(245.10m, pay);
    }

    [Fact]
    public void EarnedHoursCalculator_SystemicDowntimeExceedingShift_CapsCleanlyWithoutDoublePay()
    {
        var now = new DateTimeOffset(2026, 12, 24, 16, 0, 0, TimeSpan.Zero);
        var operation = new Operation(1, "OP-ASM", "Assembly", 1, NormPerHour: 10m, KpiWeight: 1.0m);
        var entries = new[]
        {
            new OperationWorkEntry(operation, new OperationStats(GoodQty: 25m, DefectQty: 0m, PalletsCount: 2, LastScanAt: now))
        };
        var auxLogs = new[]
        {
            new AuxiliaryWorkLog(1, 1, 7, 1, now.AddHours(-2), now, DurationMinutes: 120m, Status: "auto_approved", ApprovedBy: null)
        };
        var multiplierPolicy = new KpiMultiplierPolicy(0.80m, 1.00m, 1.40m, 8.00m);
        var progressivePolicy = new ProgressiveTierPayPolicy(multiplierPolicy);

        var summary = EarnedHoursCalculator.CalculateShiftSummary(
            employeeId: 7,
            shiftElapsedHours: 8m,
            operationEntries: entries,
            auxiliaryLogs: auxLogs,
            policy: multiplierPolicy,
            payPolicy: progressivePolicy,
            systemicDowntimeHours: 10m);

        Assert.Equal(8.0000m, summary.ApprovedAuxiliaryHours);
        Assert.Equal(0.0000m, summary.ProductionHours);
        Assert.Equal(0.0000m, summary.ShiftEfficiency);
        Assert.Equal(multiplierPolicy.BaseMultiplier, summary.KpiMultiplier);

        var pay = EarnedHoursCalculator.CalculateShiftPay(summary, 250m, progressivePolicy);
        Assert.Equal(2000.00m, pay);
    }

    [Fact]
    public void EarnedHoursCalculator_ZeroOutputWithPositiveProductionHours_AppliesMinMultiplier()
    {
        var multiplierPolicy = new KpiMultiplierPolicy(0.80m, 1.00m, 1.40m, 8.00m);
        var standardPolicy = new StandardEarnedHoursPayPolicy(multiplierPolicy);
        var progressivePolicy = new ProgressiveTierPayPolicy(multiplierPolicy);

        var standardSummary = EarnedHoursCalculator.CalculateShiftSummary(
            employeeId: 3,
            shiftElapsedHours: 6m,
            operationEntries: [],
            auxiliaryLogs: [],
            policy: multiplierPolicy,
            payPolicy: standardPolicy);

        var progressiveSummary = EarnedHoursCalculator.CalculateShiftSummary(
            employeeId: 3,
            shiftElapsedHours: 6m,
            operationEntries: [],
            auxiliaryLogs: [],
            policy: multiplierPolicy,
            payPolicy: progressivePolicy);

        Assert.Equal(6.0000m, standardSummary.ProductionHours);
        Assert.Equal(0.0000m, standardSummary.ShiftEfficiency);
        Assert.Equal(0.8000m, standardSummary.KpiMultiplier);
        Assert.Equal(0.8000m, progressiveSummary.KpiMultiplier);
        Assert.Equal(960.00m, EarnedHoursCalculator.CalculateShiftPay(standardSummary, 200m, standardPolicy));
        Assert.Equal(960.00m, EarnedHoursCalculator.CalculateShiftPay(progressiveSummary, 200m, progressivePolicy));
    }

    public static TheoryData<decimal, decimal, decimal> ProgressiveTierBoundaryCases => new()
    {
        { 0.8499m, 1.00m, 0.8000m },
        { 0.85m, 1.00m, 1.0000m },
        { 0.9999m, 1.00m, 1.0000m },
        { 1.00m, 1.00m, 1.1500m },
        { 1.1999m, 1.00m, 1.1500m },
        { 1.20m, 1.00m, 1.3500m },
        { 0.8499m, 0.90m, 0.8000m },
        { 0.85m, 0.90m, 0.9000m },
        { 0.9999m, 0.90m, 0.9000m },
        { 1.00m, 0.90m, 1.0350m },
        { 1.1999m, 0.90m, 1.0350m },
        { 1.20m, 0.90m, 1.2150m }
    };

    [Theory]
    [MemberData(nameof(ProgressiveTierBoundaryCases))]
    public void ProgressiveTierPayPolicy_RespectsExactTierBoundariesWithQualityFactor(
        decimal efficiency,
        decimal qualityFactor,
        decimal expectedMultiplier)
    {
        var policy = new ProgressiveTierPayPolicy(new KpiMultiplierPolicy(0.80m, 1.00m, 1.40m, 8.00m));

        var actual = policy.CalculateMultiplier(efficiency, qualityFactor);

        Assert.Equal(expectedMultiplier, actual);
    }

    [Fact]
    public void PersonalAttendanceShiftTimePolicy_HandlesExtremeDurationsAndFallbacks()
    {
        var start = new DateTimeOffset(2026, 12, 24, 8, 0, 0, TimeSpan.Zero);
        var shift = new Shift(1, 1, "Day", start, null, true);
        var policy = new PersonalAttendanceShiftTimePolicy();

        Assert.Equal(0.2500m, policy.CalculateShiftHours(shift, start.AddMinutes(15), 8m, start, null));
        Assert.Equal(0.2500m, policy.CalculateShiftHours(shift, start.AddMinutes(5), 8m, start, null));
        Assert.Equal(4.0000m, policy.CalculateShiftHours(shift, start.AddHours(8), 8m, start, start.AddHours(4)));
        Assert.Equal(14.0000m, policy.CalculateShiftHours(shift, start.AddHours(14), 8m, start, start.AddHours(14)));
        Assert.Equal(16.0000m, policy.CalculateShiftHours(shift, start.AddHours(24), 8m, start, null));
        Assert.Equal(0.2500m, policy.CalculateShiftHours(shift, start.AddHours(8), 8m, start.AddHours(3), start.AddHours(2)));
        Assert.Equal(6.0000m, policy.CalculateShiftHours(shift, start.AddHours(6), 8m, null, null));
        Assert.Equal(8.0000m, policy.CalculateShiftHours(shift, start.AddHours(12), 8m, null, null));
        Assert.Equal(1.0000m, policy.CalculateShiftHours(shift, start.AddMinutes(15), 8m, null, null));
    }

    [Fact]
    public void PartialBatchPalletFlowPolicy_HandlesZeroGoodPartialExactCompletionAndOverflow()
    {
        var pallet = new Pallet(1, "PAL-EDGE", 1, 50m, "in_production");
        var policy = new PartialBatchPalletFlowPolicy();

        var defectOnlyPartial = policy.Evaluate(pallet, availableQty: 50m, defectQty: 12.5m, requestedGoodQty: 0m, allowPartialCompletion: true);
        Assert.True(defectOnlyPartial.IsValid);
        Assert.Equal(0m, defectOnlyPartial.GoodQty);
        Assert.Equal(37.5m, defectOnlyPartial.RemainingQty);
        Assert.False(defectOnlyPartial.CompletesStage);

        var exactCompletion = policy.Evaluate(pallet, availableQty: 50m, defectQty: 12.5m, requestedGoodQty: 37.5m, allowPartialCompletion: true);
        Assert.True(exactCompletion.IsValid);
        Assert.Equal(37.5m, exactCompletion.GoodQty);
        Assert.Equal(0m, exactCompletion.RemainingQty);
        Assert.True(exactCompletion.CompletesStage);

        var overflow = policy.Evaluate(pallet, availableQty: 50m, defectQty: 12.5m, requestedGoodQty: 38.0m, allowPartialCompletion: true);
        Assert.False(overflow.IsValid);
        Assert.Equal("QTY_EXCEEDS_AVAILABLE", overflow.ErrorCode);
    }

    [Fact]
    public void DefectAndScanRulePolicies_RejectWhitespaceReasonAndFallbackWhenReworkDisabled()
    {
        var employee = new Employee(1, "Operator One", "B-001", 1, "Operator", IsActive: true);
        var operation = new Operation(1, "OP-QC", "Quality Check", 1, 20m, 1.0m, IsActive: true);
        var scanRulePolicy = new StandardScanRulePolicy();
        var reworkPolicy = new ReworkQueueDefectPolicy();
        var scrapPolicy = new ScrapOnlyDefectPolicy();
        var requireReasonProfile = FactoryPresets.SerializedQc;

        var scanRuleDecision = scanRulePolicy.Validate(new ScanRuleContext(
            employee,
            operation,
            null,
            DefectQty: 1.5m,
            RequestedGoodQty: 8.5m,
            DefectReasonCode: "   \t  ",
            Profile: requireReasonProfile));
        Assert.False(scanRuleDecision.IsAllowed);
        Assert.Equal("DEFECT_REASON_REQUIRED", scanRuleDecision.ErrorCode);

        var reworkMissingReason = reworkPolicy.Evaluate(1.5m, 10m, reworkEnabled: true, requireDefectReason: true, defectReasonCode: "   \t  ");
        Assert.False(reworkMissingReason.IsValid);
        Assert.Equal("DEFECT_REASON_REQUIRED", reworkMissingReason.ErrorCode);

        var scrapMissingReason = scrapPolicy.Evaluate(1.5m, 10m, reworkEnabled: false, requireDefectReason: true, defectReasonCode: "   \t  ");
        Assert.False(scrapMissingReason.IsValid);
        Assert.Equal("DEFECT_REASON_REQUIRED", scrapMissingReason.ErrorCode);

        var reworkDisabledFallback = reworkPolicy.Evaluate(3.25m, 10m, reworkEnabled: false, requireDefectReason: true, defectReasonCode: "BENT_PIN");
        Assert.True(reworkDisabledFallback.IsValid);
        Assert.Equal(3.25m, reworkDisabledFallback.ScrapQty);
        Assert.Equal(0m, reworkDisabledFallback.ReworkQty);
        Assert.False(reworkDisabledFallback.QueueForRework);
    }

    [Fact]
    public void SlidingWindowPaceLimiter_EnforcesPerOperationOverrideReleaseAndBurstWindow()
    {
        var limiter = new SlidingWindowPaceLimiter(new PaceLimiterOptions(
            minimumIntervalBetweenScans: TimeSpan.FromSeconds(2),
            maxScansPerWindow: 3,
            windowDuration: TimeSpan.FromSeconds(20)));
        var start = new DateTimeOffset(2026, 12, 24, 10, 0, 0, TimeSpan.Zero);

        Assert.True(limiter.TryAcquire("EMP-200", start, TimeSpan.FromSeconds(6)).IsAllowed);

        var overrideBlocked = limiter.TryAcquire("EMP-200", start.AddSeconds(4), TimeSpan.FromSeconds(6));
        Assert.False(overrideBlocked.IsAllowed);
        Assert.Equal("PACE_TOO_FAST", overrideBlocked.RejectionCode);
        Assert.Equal(TimeSpan.FromSeconds(2), overrideBlocked.RetryAfter);

        limiter.ReleaseAttempt("EMP-200", start);
        Assert.True(limiter.TryAcquire("EMP-200", start.AddSeconds(1), TimeSpan.FromSeconds(6)).IsAllowed);

        Assert.True(limiter.TryAcquire("EMP-200", start.AddSeconds(7)).IsAllowed);
        Assert.True(limiter.TryAcquire("EMP-200", start.AddSeconds(10)).IsAllowed);

        var burstBlocked = limiter.TryAcquire("EMP-200", start.AddSeconds(13));
        Assert.False(burstBlocked.IsAllowed);
        Assert.Equal("PACE_WINDOW_EXCEEDED", burstBlocked.RejectionCode);
        Assert.Equal(TimeSpan.FromSeconds(8), burstBlocked.RetryAfter);

        Assert.True(limiter.TryAcquire("EMP-200", start.AddSeconds(21)).IsAllowed);
    }

    [Fact]
    public void ProductRouteValidator_RejectsTrapsInConfiguredRoutes()
    {
        var operations = new Dictionary<int, Operation>
        {
            [1] = new Operation(1, "OP-ASM", "Assembly", 10, 20m, 1.0m, IsActive: true),
            [2] = new Operation(2, "OP-PACK", "Packing", 20, 30m, 1.0m, IsActive: true, IsPacking: true),
            [3] = new Operation(3, "OP-SALE", "Final Sale", 30, 50m, 1.0m, IsActive: true, IsFinalSale: true),
            [4] = new Operation(4, "OP-OLD", "Archived", 40, 10m, 1.0m, IsActive: false)
        };

        Assert.False(ProductRouteValidator.Validate([(1, 10), (2, 10)], operations).IsValid);
        Assert.False(ProductRouteValidator.Validate([(1, 10), (1, 20)], operations).IsValid);
        Assert.False(ProductRouteValidator.Validate([(4, 10), (2, 20)], operations).IsValid);
        Assert.False(ProductRouteValidator.Validate([(1, 10), (3, 20), (2, 30)], operations).IsValid);
    }

    [Fact]
    public void FactoryPolicyRegistry_SupportsCustomPayPolicyOverrideAndNewKey()
    {
        var registry = new FactoryPolicyRegistry();
        var overrideStandard = new TestCustomPayPolicy("STANDARD", 1.2500m);
        var customKeyPolicy = new TestCustomPayPolicy("night_shift_bonus", 1.3333m);

        registry.RegisterPayPolicy(overrideStandard);
        registry.RegisterPayPolicy(customKeyPolicy);

        var resolvedOverride = registry.ResolvePayPolicy("standard");
        var resolvedCustom = registry.ResolvePayPolicy("NIGHT_SHIFT_BONUS");

        Assert.Same(overrideStandard, resolvedOverride);
        Assert.Same(customKeyPolicy, resolvedCustom);
        Assert.Equal(1.2500m, resolvedOverride.CalculateMultiplier(0.90m, 0.90m));
        Assert.Equal(1.3333m, resolvedCustom.CalculateMultiplier(0.90m, 0.90m));
    }

    private sealed class TestCustomPayPolicy : IKpiPayPolicy
    {
        private readonly decimal _fixedMultiplier;

        public TestCustomPayPolicy(string policyName, decimal fixedMultiplier)
        {
            PolicyName = policyName;
            _fixedMultiplier = fixedMultiplier;
        }

        public string PolicyName { get; }

        public decimal CalculateMultiplier(decimal shiftEfficiency, decimal qualityFactor) => _fixedMultiplier;

        public decimal CalculateShiftPay(ShiftKpiSummary summary, decimal baseHourlyRate) =>
            Math.Round(summary.ShiftHours * baseHourlyRate * _fixedMultiplier, 2);
    }
}
