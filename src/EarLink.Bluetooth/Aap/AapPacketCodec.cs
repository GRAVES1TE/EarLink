using EarLink.Core.Models;

namespace EarLink.Bluetooth.Aap;

/// <summary>
/// Кодек пакетов Apple Accessory Protocol (AAP, L2CAP PSM 0x1001).
/// Реализовано с нуля по открытым спецификациям протокола.
/// </summary>
public static class AapPacketCodec
{
    public const ushort L2CapPsm = 0x1001;
    public static readonly Guid AapServiceUuid = new("74ec2172-0bad-4d01-8f77-997b2be0722a");

    // Базовый заголовок AAP: 04 00 04 00
    private static ReadOnlySpan<byte> Header => [0x04, 0x00, 0x04, 0x00];

    public static byte[] BuildHandshake() =>
        [0x00, 0x00, 0x04, 0x00, 0x01, 0x00, 0x02, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00];

    public static byte[] BuildRequestNotifications() =>
        [0x04, 0x00, 0x04, 0x00, 0x0F, 0x00, 0xFF, 0xFF, 0xFF, 0xFF];

    public static byte[] BuildEnableFeatures() =>
        [0x04, 0x00, 0x04, 0x00, 0x4D, 0x00, 0xFF, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00];

    /// <summary>
    /// Команда настройки параметра (opcode 0x09).
    /// </summary>
    public static byte[] BuildControlCommand(byte settingId, byte value1, byte value2 = 0x00, byte value3 = 0x00, byte value4 = 0x00) =>
        [0x04, 0x00, 0x04, 0x00, 0x09, 0x00, settingId, value1, value2, value3, value4];

    public static byte[] BuildSetNoiseControl(NoiseControlMode mode)
    {
        if (mode == NoiseControlMode.Unknown)
            throw new ArgumentOutOfRangeException(nameof(mode), "NoiseControlMode.Unknown cannot be sent.");

        return BuildControlCommand(0x0D, (byte)mode);
    }

    public static byte[] BuildSetConversationAwareness(bool enabled) =>
        BuildControlCommand(0x28, enabled ? (byte)0x01 : (byte)0x02);

    public static byte[] BuildSetPersonalizedVolume(bool enabled) =>
        BuildControlCommand(0x26, enabled ? (byte)0x01 : (byte)0x02);

    public static byte[] BuildSetLoudSoundReduction(bool enabled) =>
        BuildControlCommand(0x27, enabled ? (byte)0x01 : (byte)0x02);

    public static byte[] BuildSetOneBudAnc(bool enabled) =>
        BuildControlCommand(0x1B, enabled ? (byte)0x01 : (byte)0x02);

    public static byte[] BuildSetVolumeSwipe(bool enabled) =>
        BuildControlCommand(0x25, enabled ? (byte)0x01 : (byte)0x02);

    public static byte[] BuildSetStemHold(bool isLeft, StemPressAction action) =>
        BuildControlCommand(isLeft ? (byte)0x12 : (byte)0x13, (byte)action);

    public static bool TryParseNoiseControlNotification(ReadOnlySpan<byte> packet, out NoiseControlMode mode)
    {
        mode = NoiseControlMode.Unknown;
        if (packet.Length < 8 || !packet[..4].SequenceEqual(Header))
            return false;

        // Входящее уведомление настройки: 04 00 04 00 09 00 0D <mode>
        if (packet[4] == 0x09 && packet[5] == 0x00 && packet[6] == 0x0D)
        {
            byte raw = packet[7];
            if (Enum.IsDefined(typeof(NoiseControlMode), raw) && raw != 0x00)
            {
                mode = (NoiseControlMode)raw;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Разбор пакета точного заряда батареи (opcode 0x04, шаг 1%).
    /// Формат: 04 00 04 00 04 00 <count> [<componentId> 0x01 <level> <status> 0x01] * count
    /// </summary>
    public static bool TryParseBatteryNotification(ReadOnlySpan<byte> packet, out BatteryState? battery)
    {
        battery = null;
        if (packet.Length < 12 || !packet[..4].SequenceEqual(Header))
            return false;

        if (packet[4] != 0x04 || packet[5] != 0x00)
            return false;

        int count = packet[6];
        if (count <= 0 || packet.Length < 7 + count * 5)
            return false;

        var left = BatteryReading.Unavailable;
        var right = BatteryReading.Unavailable;
        var caseBat = BatteryReading.Unavailable;

        for (int i = 0; i < count; i++)
        {
            int offset = 7 + i * 5;
            byte component = packet[offset];
            byte level = packet[offset + 2];
            byte status = packet[offset + 3];

            bool charging = status == 0x01;
            bool disconnected = status == 0x04 || level > 100;
            var reading = disconnected ? BatteryReading.Unavailable : new BatteryReading(level, charging);

            switch (component)
            {
                case 0x02: // Right
                    right = reading;
                    break;
                case 0x04: // Left
                    left = reading;
                    break;
                case 0x08: // Case
                    caseBat = reading;
                    break;
            }
        }

        battery = new BatteryState(left, right, caseBat, IsExactOnePercent: true);
        return true;
    }
}
