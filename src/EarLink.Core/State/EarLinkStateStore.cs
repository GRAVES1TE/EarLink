using EarLink.Core.Contracts;
using EarLink.Core.Models;

namespace EarLink.Core.State;

/// <summary>
/// Единый потокобезопасный источник состояния устройства для трея, карточки кейса и основного окна.
/// </summary>
public sealed class EarLinkStateStore
{
    private readonly object _gate = new();
    private DeviceState _current = DeviceState.Initial;

    public event EventHandler<DeviceState>? StateChanged;

    public DeviceState Current
    {
        get
        {
            lock (_gate)
            {
                return _current;
            }
        }
    }

    public void ApplyBleSnapshot(BleContinuitySnapshot snapshot, string? displayName = null, string? classicMac = null)
    {
        DeviceState updated;
        lock (_gate)
        {
            // Если уже есть точный заряд 1% из AAP и он свежий, не перезатираем его грубым 10% шагом из BLE.
            var battery = _current.AapStatus == AapTransportStatus.Connected && _current.Battery.IsExactOnePercent
                ? _current.Battery
                : snapshot.Battery;

            updated = _current with
            {
                DisplayName = string.IsNullOrWhiteSpace(displayName) ? _current.DisplayName : displayName,
                Model = snapshot.Model != HeadphoneModel.Unknown ? snapshot.Model : _current.Model,
                ClassicMacAddress = classicMac ?? _current.ClassicMacAddress,
                LastBleAddress = snapshot.BleAddressFormatted,
                LastRssi = snapshot.Rssi,
                IsBleVisible = true,
                IsIrkMatched = snapshot.IsIrkMatched,
                IsLidOpen = snapshot.IsLidOpen,
                LidOpenCounter = snapshot.LidOpenCounter,
                Battery = battery,
                EarDetection = snapshot.EarDetection,
                LastUpdatedUtc = snapshot.ReceivedUtc
            };
            _current = updated;
        }

        StateChanged?.Invoke(this, updated);
    }

    public void UpdateAapStatus(AapTransportStatus status, string? detail = null)
    {
        DeviceState updated;
        lock (_gate)
        {
            updated = _current with
            {
                AapStatus = status,
                AapStatusDetail = detail,
                LastUpdatedUtc = DateTimeOffset.UtcNow
            };
            _current = updated;
        }

        StateChanged?.Invoke(this, updated);
    }

    public void ApplyAapNoiseControl(NoiseControlMode mode)
    {
        DeviceState updated;
        lock (_gate)
        {
            updated = _current with
            {
                AapSettings = _current.AapSettings with { NoiseControl = mode },
                LastUpdatedUtc = DateTimeOffset.UtcNow
            };
            _current = updated;
        }

        StateChanged?.Invoke(this, updated);
    }

    public void ApplyAapExactBattery(BatteryState exactBattery)
    {
        DeviceState updated;
        lock (_gate)
        {
            updated = _current with
            {
                Battery = exactBattery with { IsExactOnePercent = true },
                LastUpdatedUtc = DateTimeOffset.UtcNow
            };
            _current = updated;
        }

        StateChanged?.Invoke(this, updated);
    }

    public void UpdateAudioConnected(bool isConnected, string? displayName = null, string? classicMac = null)
    {
        DeviceState updated;
        lock (_gate)
        {
            updated = _current with
            {
                IsAudioConnected = isConnected,
                DisplayName = string.IsNullOrWhiteSpace(displayName) ? _current.DisplayName : displayName,
                ClassicMacAddress = classicMac ?? _current.ClassicMacAddress,
                LastUpdatedUtc = DateTimeOffset.UtcNow
            };
            _current = updated;
        }

        StateChanged?.Invoke(this, updated);
    }
}
