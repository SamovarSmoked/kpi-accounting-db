using System.Security.Cryptography;

namespace KpiSystem.Domain;

public static class WorkerQrTokenGenerator
{
    public const string Prefix = "KPIW:";

    public static string Generate(string badgeCode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(badgeCode);
        var normalizedBadge = badgeCode.Trim().ToUpperInvariant();
        var randomHex = RandomNumberGenerator.GetHexString(12, lowercase: false);
        return $"{Prefix}{normalizedBadge}:{randomHex}";
    }

    public static bool IsWorkerQrToken(string? value)
    {
        return !string.IsNullOrWhiteSpace(value) &&
               value.Trim().StartsWith(Prefix, StringComparison.OrdinalIgnoreCase);
    }
}
