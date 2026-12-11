using EarLink.Core.Contracts;
using EarLink.Core.Models;

namespace EarLink.Bluetooth.Continuity;

/// <summary>
/// Декодер Apple BLE Continuity пакетов (Company ID 0x004C, Type 0x07 Proximity Pairing).
/// Реализовано с нуля по открытым спецификациям BLE Continuity.
/// </summary>
public static class ContinuityPacketParser
{
    public const ushort AppleCompanyId = 0x004C;
    public const byte ProximityPairingType = 0x07;
    public const int MinimumPayloadLength = 10;

    public static bool TryParse(
        ulong bleAddress,
        short rssi,
        ReadOnlySpan<byte> manufacturerData,
        bool isIrkMatched,
        out BleContinuitySnapshot? snapshot)
    {
        snapshot = null;

        // Внутри Apple Manufacturer Data (0x004C) может быть несколько TLV-блоков; ищем тип 0x07 (Proximity Pairing).
        int offset = FindProximityPairingOffset(manufacturerData);
        if (offset < 0)
            return false;

        var slice = manufacturerData[offset..];
        if (slice.Length < MinimumPayloadLength)
            return false;

        // slice[0] = 0x07 (Type)
        // slice[1] = длина данных (обычно 0x19 = 25 байт, всего 27 байт)
        // slice[2] = префикс (обычно 0x01)
        ushort rawModelId = (ushort)((slice[3] << 8) | slice[4]);
        var model = Enum.IsDefined(typeof(HeadphoneModel), rawModelId)
            ? (HeadphoneModel)rawModelId
            : HeadphoneModel.Unknown;

        // Если модель неизвестна и это не подтверждённый IRK-пакет — отсекаем (другие Apple-устройства: HomePod, Beats и т.д.)
        if (model == HeadphoneModel.Unknown && !isIrkMatched)
            return false;

        byte status = slice[5];
        byte batteryByte1 = slice[6];
        byte batteryByte2 = slice[7];
        byte lidByte = slice[8];

        // Бит 5 (0x20) указывает, инвертированы ли роли Left/Right (какой наушник транслирует как primary).
        bool isFlipped = (status & 0x20) == 0;

        int primaryRaw = (batteryByte1 >> 4) & 0x0F;
        int secondaryRaw = batteryByte1 & 0x0F;
        int caseRaw = batteryByte2 & 0x0F;

        bool primaryCharging = (batteryByte2 & 0x10) != 0;
        bool secondaryCharging = (batteryByte2 & 0x20) != 0;
        bool caseCharging = (batteryByte2 & 0x40) != 0;

        bool primaryInEar = (status & 0x02) != 0;
        bool primaryInCase = (status & 0x04) != 0;
        bool secondaryInEar = (status & 0x08) != 0;
        bool secondaryInCase = (status & 0x10) != 0;

        int leftRaw = isFlipped ? primaryRaw : secondaryRaw;
        int rightRaw = isFlipped ? secondaryRaw : primaryRaw;

        bool leftCharging = isFlipped ? primaryCharging : secondaryCharging;
        bool rightCharging = isFlipped ? secondaryCharging : primaryCharging;

        bool leftInEar = isFlipped ? primaryInEar : secondaryInEar;
        bool rightInEar = isFlipped ? secondaryInEar : primaryInEar;

        bool leftInCase = isFlipped ? primaryInCase : secondaryInCase;
        bool rightInCase = isFlipped ? secondaryInCase : primaryInCase;

        // Бит 3 (0x08): 0 = крышка открыта, 1 = крышка закрыта; младшие 3 бита — счётчик открытий.
        // Калибровка на AirPods Pro 2 (USB-C): когда оба наушника в ушах и кейс не на связи (Case == 0x0F),
        // наушники шлют LidByte=0x11 с нулевым битом 3 — в этом состоянии крышка НЕ считается открытой.
        var caseBattery = DecodeBattery(caseRaw, caseCharging);
        bool isLidOpen = (lidByte & 0x08) == 0 && (caseBattery.IsAvailable || leftInCase || rightInCase);
        byte lidCounter = (byte)(lidByte & 0x07);

        var battery = new BatteryState(
            Left: DecodeBattery(leftRaw, leftCharging),
            Right: DecodeBattery(rightRaw, rightCharging),
            Case: caseBattery,
            IsExactOnePercent: false);

        var earDetection = new EarDetectionState(
            LeftInEar: leftInEar,
            RightInEar: rightInEar,
            LeftInCase: leftInCase,
            RightInCase: rightInCase);

        snapshot = new BleContinuitySnapshot(
            BleAddress: bleAddress,
            BleAddressFormatted: FormatBluetoothAddress(bleAddress),
            Rssi: rssi,
            Model: model,
            IsIrkMatched: isIrkMatched,
            IsLidOpen: isLidOpen,
            LidOpenCounter: lidCounter,
            Battery: battery,
            EarDetection: earDetection,
            RawPayload: slice.ToArray(),
            ReceivedUtc: DateTimeOffset.UtcNow);

        return true;
    }

    private static int FindProximityPairingOffset(ReadOnlySpan<byte> data)
    {
        int i = 0;
        while (i + 2 <= data.Length)
        {
            byte type = data[i];
            byte len = data[i + 1];

            if (type == ProximityPairingType && len >= 8)
                return i;

            if (len == 0)
                break;

            i += 2 + len;
        }

        return -1;
    }

    private static BatteryReading DecodeBattery(int rawNibble, bool isCharging)
    {
        // Значение 0..10 кодирует 0%..100% с шагом 10%; 15 (0x0F) означает «недоступно / отключён».
        if (rawNibble is < 0 or > 10)
            return BatteryReading.Unavailable;

        return new BatteryReading(rawNibble * 10, isCharging);
    }

    public static string FormatBluetoothAddress(ulong address)
    {
        return string.Create(17, address, static (span, addr) =>
        {
            const string hex = "0123456789ABCDEF";
            int pos = 0;
            for (int shift = 40; shift >= 0; shift -= 8)
            {
                byte b = (byte)((addr >> shift) & 0xFF);
                span[pos++] = hex[b >> 4];
                span[pos++] = hex[b & 0x0F];
                if (shift > 0)
                    span[pos++] = ':';
            }
        });
    }
}
