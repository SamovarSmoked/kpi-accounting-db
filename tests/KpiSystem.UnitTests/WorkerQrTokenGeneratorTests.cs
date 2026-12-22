using KpiSystem.Domain;

namespace KpiSystem.UnitTests;

public sealed class WorkerQrTokenGeneratorTests
{
    [Fact]
    public void Generate_ProducesNormalizedPrefixedTokenWith12HexChars()
    {
        var token = WorkerQrTokenGenerator.Generate("  emp-007 ");

        Assert.StartsWith("KPIW:EMP-007:", token);
        var suffix = token["KPIW:EMP-007:".Length..];
        Assert.Equal(12, suffix.Length);
        Assert.All(suffix, ch => Assert.True(Uri.IsHexDigit(ch) && (!char.IsLetter(ch) || char.IsUpper(ch))));
    }

    [Fact]
    public void Generate_ProducesUniqueTokensAcrossCalls()
    {
        var first = WorkerQrTokenGenerator.Generate("EMP-001");
        var second = WorkerQrTokenGenerator.Generate("EMP-001");

        Assert.NotEqual(first, second);
    }

    [Theory]
    [InlineData("KPIW:EMP-001:ABCDEF123456", true)]
    [InlineData("kpiw:emp-002:112233445566", true)]
    [InlineData("EMP-001", false)]
    [InlineData("PLT-RTX4070-001", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsWorkerQrToken_DetectsPrefixCorrectly(string? candidate, bool expected)
    {
        Assert.Equal(expected, WorkerQrTokenGenerator.IsWorkerQrToken(candidate));
    }
}
