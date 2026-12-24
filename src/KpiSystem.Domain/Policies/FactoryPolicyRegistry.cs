using KpiSystem.Domain.Policies.Custom;

namespace KpiSystem.Domain.Policies;

public sealed class FactoryPolicyRegistry
{
    private readonly Dictionary<string, IKpiPayPolicy> _payPolicies = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, IShiftTimePolicy> _shiftTimePolicies = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, IDefectDispositionPolicy> _defectPolicies = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, IPalletFlowPolicy> _palletFlowPolicies = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, IScanRulePolicy> _scanRulePolicies = new(StringComparer.OrdinalIgnoreCase);

    public FactoryPolicyRegistry(KpiMultiplierPolicy? multiplierPolicy = null)
    {
        var effectiveMultiplierPolicy = multiplierPolicy ?? new KpiMultiplierPolicy();

        RegisterPayPolicy(new StandardEarnedHoursPayPolicy(effectiveMultiplierPolicy));
        RegisterPayPolicy(new ProgressiveTierPayPolicy(effectiveMultiplierPolicy));

        RegisterShiftTimePolicy(new GlobalShiftTimePolicy());
        RegisterShiftTimePolicy(new PersonalAttendanceShiftTimePolicy());

        RegisterDefectPolicy(new ScrapOnlyDefectPolicy());
        RegisterDefectPolicy(new ReworkQueueDefectPolicy());

        RegisterPalletFlowPolicy(new SingleScanPalletFlowPolicy());
        RegisterPalletFlowPolicy(new PartialBatchPalletFlowPolicy());

        RegisterScanRulePolicy(new StandardScanRulePolicy());

        CustomPolicyRegistration.Register(this);
    }

    public void RegisterPayPolicy(IKpiPayPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(policy);
        RegisterEntry(_payPolicies, policy.PolicyName, policy, nameof(policy));
    }

    public void RegisterShiftTimePolicy(IShiftTimePolicy policy)
    {
        ArgumentNullException.ThrowIfNull(policy);
        RegisterEntry(_shiftTimePolicies, policy.PolicyName, policy, nameof(policy));
    }

    public void RegisterDefectPolicy(IDefectDispositionPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(policy);
        RegisterEntry(_defectPolicies, policy.PolicyName, policy, nameof(policy));
    }

    public void RegisterPalletFlowPolicy(IPalletFlowPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(policy);
        RegisterEntry(_palletFlowPolicies, policy.PolicyName, policy, nameof(policy));
    }

    public void RegisterScanRulePolicy(IScanRulePolicy policy)
    {
        ArgumentNullException.ThrowIfNull(policy);
        RegisterEntry(_scanRulePolicies, policy.PolicyName, policy, nameof(policy));
    }

    public IKpiPayPolicy ResolvePayPolicy(string name) =>
        ResolveEntry(_payPolicies, name, "pay policy");

    public IShiftTimePolicy ResolveShiftTimePolicy(string name) =>
        ResolveEntry(_shiftTimePolicies, name, "shift time policy");

    public IDefectDispositionPolicy ResolveDefectPolicy(string name) =>
        ResolveEntry(_defectPolicies, name, "defect disposition policy");

    public IPalletFlowPolicy ResolvePalletFlowPolicy(string name) =>
        ResolveEntry(_palletFlowPolicies, name, "pallet flow policy");

    public IScanRulePolicy ResolveScanRulePolicy(string name) =>
        ResolveEntry(_scanRulePolicies, name, "scan rule policy");

    private static void RegisterEntry<TPolicy>(
        Dictionary<string, TPolicy> registry,
        string key,
        TPolicy policy,
        string parameterName)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            throw new ArgumentException("Policy name cannot be empty.", parameterName);
        }

        registry[key.Trim()] = policy;
    }

    private static TPolicy ResolveEntry<TPolicy>(
        Dictionary<string, TPolicy> registry,
        string name,
        string policyCategory)
    {
        if (!string.IsNullOrWhiteSpace(name) && registry.TryGetValue(name.Trim(), out var policy))
        {
            return policy;
        }

        var availableKeys = string.Join(", ", registry.Keys.OrderBy(key => key, StringComparer.OrdinalIgnoreCase));
        throw new InvalidOperationException(
            $"Unknown {policyCategory} '{name}'. Available keys: {availableKeys}.");
    }
}
