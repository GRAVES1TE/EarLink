using EarLink.Bluetooth.Continuity;
using EarLink.Core.Models;

namespace EarLink.Tests;

public sealed class ContinuityPacketParserTests
{
    [Fact]
    public void TryParse_ValidAirPodsPro2UsbC_DecodesBatteryLidAndEarDetection()
    {
        // Type=0x07, Len=0x19, Prefix=0x01, Model=0x2420 (Pro 2 USB-C)
        // Status=0x02 (flipped=true т.к. bit5==0 -> Left=primary, Right=secondary; primaryInEar=true)
        // Battery1=0x98 (primary=9 -> 90%, secondary=8 -> 80%)
        // Battery2=0x56 (case=6 -> 60%, primaryCharging=true (0x10), caseCharging=true (0x40))
        // Lid=0x03 (bit3==0 -> Open, counter=3)
        byte[] payload =
        [
            0x07, 0x19, 0x01, 0x24, 0x20, 0x02, 0x98, 0x56, 0x03, 0x00,
            0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00
        ];

        bool ok = ContinuityPacketParser.TryParse(0x41AABBCCDDEEUL, -52, payload, isIrkMatched: true, out var snap);

        Assert.True(ok);
        Assert.NotNull(snap);
        Assert.Equal(HeadphoneModel.AirPodsPro2UsbC, snap!.Model);
        Assert.Equal(90, snap.Battery.Left.Percent);
        Assert.True(snap.Battery.Left.IsCharging);
        Assert.Equal(80, snap.Battery.Right.Percent);
        Assert.False(snap.Battery.Right.IsCharging);
        Assert.Equal(60, snap.Battery.Case.Percent);
        Assert.True(snap.Battery.Case.IsCharging);
        Assert.True(snap.EarDetection.LeftInEar);
        Assert.False(snap.EarDetection.RightInEar);
        Assert.True(snap.IsLidOpen);
        Assert.Equal(3, snap.LidOpenCounter);
        Assert.True(snap.IsIrkMatched);
        Assert.Equal("41:AA:BB:CC:DD:EE", snap.BleAddressFormatted);
    }

    [Fact]
    public void TryParse_UnavailableBatteryNibble0x0F_ReturnsUnavailable()
    {
        // Case=0x0F (недоступно), Right=0x0F (недоступно), Left=10 (100%), Lid=0x09 (bit3==1 -> Closed, counter=1)
        byte[] payload = [0x07, 0x19, 0x01, 0x24, 0x20, 0x00, 0xAF, 0x0F, 0x09, 0x00];

        bool ok = ContinuityPacketParser.TryParse(0x410011223344UL, -60, payload, false, out var snap);

        Assert.True(ok);
        Assert.Equal(100, snap!.Battery.Left.Percent);
        Assert.False(snap.Battery.Right.IsAvailable);
        Assert.False(snap.Battery.Case.IsAvailable);
        Assert.False(snap.IsLidOpen);
        Assert.Equal(1, snap.LidOpenCounter);
    }

    [Fact]
    public void TryParse_NonProximityApplePacket_ReturnsFalse()
    {
        // Nearby Info packet (type 0x10), не Proximity Pairing (0x07)
        byte[] payload = [0x10, 0x05, 0x01, 0x1C, 0x58, 0x00, 0x00];

        bool ok = ContinuityPacketParser.TryParse(0x410011223344UL, -60, payload, false, out var snap);

        Assert.False(ok);
        Assert.Null(snap);
    }

    [Fact]
    public void TryParse_RealAirPodsPro2UsbC_InEarCaseUnavailable_LidIsNotReportedOpen()
    {
        // Реальный HEX-дамп с AirPods Pro 2 (USB-C): оба в ушах (70%/70%), кейс недоступен (0x0F), LidByte=0x11
        byte[] payload = Convert.FromHexString("07190124200B778F1100054D4C84A307DD132DA88812FBFC8D3E02");

        bool ok = ContinuityPacketParser.TryParse(0x46AE3E74C015UL, -72, payload, false, out var snap);

        Assert.True(ok);
        Assert.NotNull(snap);
        Assert.Equal(HeadphoneModel.AirPodsPro2UsbC, snap!.Model);
        Assert.Equal(70, snap.Battery.Left.Percent);
        Assert.Equal(70, snap.Battery.Right.Percent);
        Assert.False(snap.Battery.Case.IsAvailable);
        Assert.True(snap.EarDetection.BothInEar);
        Assert.False(snap.IsLidOpen);
    }

    [Fact]
    public void TryParse_RealAirPodsPro2UsbC_CaseClosedVsOpenTransition()
    {
        // Реальные HEX-дампы с AirPods Pro 2 (USB-C): оба в кейсе на зарядке (70%+, 70%+, Case 20%)
        byte[] closedPayload = Convert.FromHexString("07190124205577B25A0005063E0574A01C5A640E3236A8CD1E5FF7");
        byte[] openPayload = Convert.FromHexString("07190124205577B25300054365B2C8E07149480AB8CADCE2575FF3");

        Assert.True(ContinuityPacketParser.TryParse(0x46AE3E74C015UL, -72, closedPayload, false, out var closedSnap));
        Assert.True(ContinuityPacketParser.TryParse(0x46AE3E74C015UL, -70, openPayload, false, out var openSnap));

        Assert.False(closedSnap!.IsLidOpen);
        Assert.Equal(2, closedSnap.LidOpenCounter);
        Assert.Equal(20, closedSnap.Battery.Case.Percent);
        Assert.True(closedSnap.Battery.Left.IsCharging);
        Assert.True(closedSnap.Battery.Right.IsCharging);

        Assert.True(openSnap!.IsLidOpen);
        Assert.Equal(3, openSnap.LidOpenCounter);
    }
}
