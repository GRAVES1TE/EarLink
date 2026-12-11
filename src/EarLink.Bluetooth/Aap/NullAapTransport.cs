using EarLink.Core.Contracts;
using EarLink.Core.Models;

namespace EarLink.Bluetooth.Aap;

/// <summary>
/// Безопасный fallback-транспорт Уровня 2, когда Windows блокирует user-mode L2CAP (0x1001)
/// и отдельный мост-драйвер не установлен. Не ломает работу Уровня 1.
/// </summary>
public sealed class NullAapTransport : IAapTransport
{
    public AapTransportStatus Status { get; private set; } = AapTransportStatus.UnsupportedByOs;
    public string? StatusDetail { get; private set; } =
        "Windows блокирует user-mode L2CAP (PSM 0x1001). Работает Уровень 1 (BLE + Audio).";

    public event EventHandler<AapTransportStatus>? StatusChanged;
    public event EventHandler<NoiseControlMode>? NoiseControlChanged { add { } remove { } }
    public event EventHandler<BatteryState>? ExactBatteryReceived { add { } remove { } }
    public event EventHandler<EarDetectionState>? EarDetectionChanged { add { } remove { } }
    public event EventHandler<byte[]>? RawPacketReceived { add { } remove { } }

    public NullAapTransport(string? detail = null)
    {
        if (!string.IsNullOrWhiteSpace(detail))
            StatusDetail = detail;
    }

    public Task<bool> ConnectAsync(string classicMacAddress, CancellationToken cancellationToken = default)
    {
        Status = AapTransportStatus.UnsupportedByOs;
        StatusChanged?.Invoke(this, Status);
        return Task.FromResult(false);
    }

    public Task DisconnectAsync() => Task.CompletedTask;
    public Task<bool> SetNoiseControlAsync(NoiseControlMode mode, CancellationToken cancellationToken = default) => Task.FromResult(false);
    public Task<bool> SetConversationAwarenessAsync(bool enabled, CancellationToken cancellationToken = default) => Task.FromResult(false);
    public Task<bool> SetPersonalizedVolumeAsync(bool enabled, CancellationToken cancellationToken = default) => Task.FromResult(false);
    public Task<bool> SetLoudSoundReductionAsync(bool enabled, CancellationToken cancellationToken = default) => Task.FromResult(false);
    public Task<bool> SetOneBudAncAsync(bool enabled, CancellationToken cancellationToken = default) => Task.FromResult(false);
    public Task<bool> SetVolumeSwipeAsync(bool enabled, CancellationToken cancellationToken = default) => Task.FromResult(false);
    public Task<bool> SetStemHoldActionAsync(bool isLeft, StemPressAction action, CancellationToken cancellationToken = default) => Task.FromResult(false);
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
