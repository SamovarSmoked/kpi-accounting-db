using KpiSystem.Api;

namespace KpiSystem.UnitTests;

public sealed class BluetoothMacParserTests
{
    [Theory]
    [InlineData("1A:2B:3C:4D:5E:6F", "1A:2B:3C:4D:5E:6F")]
    [InlineData("aa-bb-cc-dd-ee-ff", "AA:BB:CC:DD:EE:FF")]
    [InlineData("010203040506", "01:02:03:04:05:06")]
    [InlineData(" 12:34:56:78:9a:bc ", "12:34:56:78:9A:BC")]
    public void TryParse_ValidFormats_NormalizesCorrectly(string rawMac, string expected)
    {
        var ok = BluetoothMacParser.TryParse(rawMac, out var parsed);

        Assert.True(ok);
        Assert.Equal(expected, BluetoothMacParser.FormatNormalized(parsed));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("11:22:33:44:55")]
    [InlineData("11:22:33:44:55:66:77")]
    [InlineData("GG:22:33:44:55:66")]
    public void TryParse_InvalidFormats_ReturnsFalse(string? rawMac)
    {
        var ok = BluetoothMacParser.TryParse(rawMac, out _);

        Assert.False(ok);
    }
}
