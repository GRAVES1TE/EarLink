using EarLink.Core.Models;

namespace EarLink.Core.Contracts;

/// <summary>
/// Декодированный снимок BLE Continuity пакета (Уровень 1).
/// </summary>
public sealed record BleContinuitySnapshot(
    ulong BleAddress,
    string BleAddressFormatted,
    short Rssi,
    HeadphoneModel Model,
    bool IsIrkMatched,
    bool IsLidOpen,
    byte LidOpenCounter,
    BatteryState Battery,
    EarDetectionState EarDetection,
    byte[] RawPayload,
    DateTimeOffset ReceivedUtc);

public interface IBleMonitor : IAsyncDisposable
{
    event EventHandler<BleContinuitySnapshot>? SnapshotReceived;
    bool IsRunning { get; }
    void Start();
    void Stop();
    void SetTargetIrk(byte[]? irk16Bytes);
}

public interface IIrkStore
{
    byte[]? LoadIrk(string deviceKey);
    void SaveIrk(string deviceKey, byte[] irk16Bytes);
    void DeleteIrk(string deviceKey);
}

/// <summary>
/// Изолированный транспорт Уровня 2 для протокола Apple Accessory Protocol (AAP).
/// Позволяет подменять реализацию (user-mode WinRT/WinSock, kernel-bridge или Null fallback).
/// </summary>
public interface IAapTransport : IAsyncDisposable
{
    AapTransportStatus Status { get; }
    string? StatusDetail { get; }

    event EventHandler<AapTransportStatus>? StatusChanged;
    event EventHandler<NoiseControlMode>? NoiseControlChanged;
    event EventHandler<BatteryState>? ExactBatteryReceived;
    event EventHandler<EarDetectionState>? EarDetectionChanged;
    event EventHandler<byte[]>? RawPacketReceived;

    Task<bool> ConnectAsync(string classicMacAddress, CancellationToken cancellationToken = default);
    Task DisconnectAsync();

    Task<bool> SetNoiseControlAsync(NoiseControlMode mode, CancellationToken cancellationToken = default);
    Task<bool> SetConversationAwarenessAsync(bool enabled, CancellationToken cancellationToken = default);
    Task<bool> SetPersonalizedVolumeAsync(bool enabled, CancellationToken cancellationToken = default);
    Task<bool> SetLoudSoundReductionAsync(bool enabled, CancellationToken cancellationToken = default);
    Task<bool> SetOneBudAncAsync(bool enabled, CancellationToken cancellationToken = default);
    Task<bool> SetVolumeSwipeAsync(bool enabled, CancellationToken cancellationToken = default);
    Task<bool> SetStemHoldActionAsync(bool isLeft, StemPressAction action, CancellationToken cancellationToken = default);
}

public sealed record AudioEndpointInfo(
    string Id,
    string FriendlyName,
    bool IsCapture,
    bool IsDefault,
    bool IsHandsFree);

public interface IAudioController : IDisposable
{
    HfpBlockMode HfpBlockMode { get; }
    IReadOnlyList<AudioEndpointInfo> GetRenderEndpoints();
    IReadOnlyList<AudioEndpointInfo> GetCaptureEndpoints();

    bool SetDefaultRenderEndpoint(string endpointId);
    bool SetDefaultCaptureEndpoint(string endpointId);

    void ConfigureSoftHfpGuard(bool enabled, string? preferredCaptureEndpointId);
    Task<bool> SetHardHfpDisabledAsync(string deviceNameContains, bool disable, CancellationToken cancellationToken = default);
}
