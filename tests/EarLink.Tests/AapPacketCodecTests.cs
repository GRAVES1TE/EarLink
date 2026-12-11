using EarLink.Bluetooth.Aap;
using EarLink.Core.Models;

namespace EarLink.Tests;

public sealed class AapPacketCodecTests
{
    [Theory]
    [InlineData(NoiseControlMode.Off, 0x01)]
    [InlineData(NoiseControlMode.NoiseCancellation, 0x02)]
    [InlineData(NoiseControlMode.Transparency, 0x03)]
    [InlineData(NoiseControlMode.Adaptive, 0x04)]
    public void BuildAndParseNoiseControl_RoundTrip(NoiseControlMode mode, byte expectedByte)
    {
        byte[] packet = AapPacketCodec.BuildSetNoiseControl(mode);

        Assert.Equal(expectedByte, packet[7]);
        Assert.True(AapPacketCodec.TryParseNoiseControlNotification(packet, out var parsed));
        Assert.Equal(mode, parsed);
    }

    [Fact]
    public void TryParseBatteryNotification_DecodesExactOnePercentReadings()
    {
        // 3 компонента: Right (0x02) = 87% not charging (0x02), Left (0x04) = 92% charging (0x01), Case (0x08) = 45% charging (0x01)
        byte[] packet =
        [
            0x04, 0x00, 0x04, 0x00, 0x04, 0x00, 0x03,
            0x02, 0x01, 87, 0x02, 0x01,
            0x04, 0x01, 92, 0x01, 0x01,
            0x08, 0x01, 45, 0x01, 0x01
        ];

        bool ok = AapPacketCodec.TryParseBatteryNotification(packet, out var bat);

        Assert.True(ok);
        Assert.NotNull(bat);
        Assert.True(bat!.IsExactOnePercent);
        Assert.Equal(92, bat.Left.Percent);
        Assert.True(bat.Left.IsCharging);
        Assert.Equal(87, bat.Right.Percent);
        Assert.False(bat.Right.IsCharging);
        Assert.Equal(45, bat.Case.Percent);
        Assert.True(bat.Case.IsCharging);
    }
}
