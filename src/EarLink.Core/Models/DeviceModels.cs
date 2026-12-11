namespace EarLink.Core.Models;

/// <summary>
/// Поддерживаемые модели наушников по Apple Continuity Model ID.
/// </summary>
public enum HeadphoneModel : ushort
{
    Unknown = 0x0000,
    AirPods1 = 0x0220,
    AirPods2 = 0x0F20,
    AirPods3 = 0x1320,
    AirPods4 = 0x1920,
    AirPods4Anc = 0x1B20,
    AirPodsPro1 = 0x0E20,
    AirPodsPro2Lightning = 0x1420,
    AirPodsPro2UsbC = 0x2420,
    AirPodsMax = 0x0A20,
    AirPodsMaxUsbC = 0x1F20
}

public readonly record struct BatteryReading(int? Percent, bool IsCharging)
{
    public bool IsAvailable => Percent is >= 0 and <= 100;
    public static BatteryReading Unavailable => new(null, false);
}

public sealed record BatteryState(
    BatteryReading Left,
    BatteryReading Right,
    BatteryReading Case,
    bool IsExactOnePercent = false)
{
    public static BatteryState Empty => new(
        BatteryReading.Unavailable,
        BatteryReading.Unavailable,
        BatteryReading.Unavailable);
}

public sealed record EarDetectionState(
    bool LeftInEar,
    bool RightInEar,
    bool LeftInCase,
    bool RightInCase)
{
    public bool AnyInEar => LeftInEar || RightInEar;
    public bool BothInEar => LeftInEar && RightInEar;
    public bool BothInCase => LeftInCase && RightInCase;

    public static EarDetectionState Unknown => new(false, false, false, false);
}

public enum NoiseControlMode : byte
{
    Unknown = 0x00,
    Off = 0x01,
    NoiseCancellation = 0x02,
    Transparency = 0x03,
    Adaptive = 0x04
}

public enum StemPressAction : byte
{
    NoiseControl = 0x05,
    Siri = 0x06,
    PlayPause = 0x01,
    NextTrack = 0x02,
    PreviousTrack = 0x03,
    Off = 0x04
}

public sealed record AapSettings(
    NoiseControlMode NoiseControl,
    bool ConversationAwareness,
    bool PersonalizedVolume,
    bool LoudSoundReduction,
    bool OneBudAnc,
    bool VolumeSwipe,
    StemPressAction LeftStemHold,
    StemPressAction RightStemHold)
{
    public static AapSettings Default => new(
        NoiseControlMode.Unknown,
        ConversationAwareness: false,
        PersonalizedVolume: false,
        LoudSoundReduction: false,
        OneBudAnc: false,
        VolumeSwipe: true,
        LeftStemHold: StemPressAction.NoiseControl,
        RightStemHold: StemPressAction.NoiseControl);
}

public enum AapTransportStatus
{
    Disconnected,
    Connecting,
    Connected,
    UnsupportedByOs,
    Faulted
}

public enum HfpBlockMode
{
    Off,
    SoftCoreAudio,
    HardDeviceDisable
}

public sealed record DeviceState(
    string DisplayName,
    HeadphoneModel Model,
    string? ClassicMacAddress,
    string? LastBleAddress,
    short LastRssi,
    bool IsBleVisible,
    bool IsIrkMatched,
    bool IsAudioConnected,
    bool IsLidOpen,
    byte LidOpenCounter,
    BatteryState Battery,
    EarDetectionState EarDetection,
    AapTransportStatus AapStatus,
    string? AapStatusDetail,
    AapSettings AapSettings,
    DateTimeOffset LastUpdatedUtc)
{
    public static DeviceState Initial => new(
        DisplayName: "Наушники не обнаружены",
        Model: HeadphoneModel.Unknown,
        ClassicMacAddress: null,
        LastBleAddress: null,
        LastRssi: -127,
        IsBleVisible: false,
        IsIrkMatched: false,
        IsAudioConnected: false,
        IsLidOpen: false,
        LidOpenCounter: 0,
        Battery: BatteryState.Empty,
        EarDetection: EarDetectionState.Unknown,
        AapStatus: AapTransportStatus.Disconnected,
        AapStatusDetail: null,
        AapSettings: AapSettings.Default,
        LastUpdatedUtc: DateTimeOffset.MinValue);
}
