using System.Diagnostics;
using System.Runtime.InteropServices;
using EarLink.Audio.Interop;
using EarLink.Core.Contracts;
using EarLink.Core.Models;

namespace EarLink.Audio;

/// <summary>
/// Управление аудиовыходами Windows Core Audio + мягкая и жёсткая блокировка Hands-Free (HFP).
/// </summary>
public sealed class CoreAudioController : IAudioController, IMMNotificationClient
{
    private readonly IMMDeviceEnumerator _enumerator;
    private readonly object _policyConfigObj;
    private readonly IPolicyConfig? _policyConfig;
    private readonly IPolicyConfigVista? _policyConfigVista;
    private readonly object _guardLock = new();

    private bool _softHfpGuardEnabled;
    private string? _preferredCaptureId;
    private bool _isRevertingDefault;
    private bool _disposed;

    public HfpBlockMode HfpBlockMode { get; private set; } = HfpBlockMode.Off;

    public CoreAudioController()
    {
        _enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
        _policyConfigObj = new PolicyConfigClientComObject();
        _policyConfig = _policyConfigObj as IPolicyConfig;
        _policyConfigVista = _policyConfigObj as IPolicyConfigVista;
        _enumerator.RegisterEndpointNotificationCallback(this);
    }

    public IReadOnlyList<AudioEndpointInfo> GetRenderEndpoints() => Enumerate(EDataFlow.eRender);
    public IReadOnlyList<AudioEndpointInfo> GetCaptureEndpoints() => Enumerate(EDataFlow.eCapture);

    public bool SetDefaultRenderEndpoint(string endpointId) => SetDefaultForAllRoles(endpointId);
    public bool SetDefaultCaptureEndpoint(string endpointId) => SetDefaultForAllRoles(endpointId);

    public void ConfigureSoftHfpGuard(bool enabled, string? preferredCaptureEndpointId)
    {
        lock (_guardLock)
        {
            _softHfpGuardEnabled = enabled;
            _preferredCaptureId = preferredCaptureEndpointId;
            if (enabled && HfpBlockMode == HfpBlockMode.Off)
                HfpBlockMode = HfpBlockMode.SoftCoreAudio;
            else if (!enabled && HfpBlockMode == HfpBlockMode.SoftCoreAudio)
                HfpBlockMode = HfpBlockMode.Off;
        }

        if (enabled && !string.IsNullOrWhiteSpace(preferredCaptureEndpointId))
        {
            var currentDefault = GetDefaultEndpointId(EDataFlow.eCapture, ERole.eCommunications)
                                 ?? GetDefaultEndpointId(EDataFlow.eCapture, ERole.eConsole);
            if (currentDefault is not null && IsHandsFreeEndpoint(currentDefault))
            {
                SetDefaultForAllRoles(preferredCaptureEndpointId);
            }
        }
    }

    public async Task<bool> SetHardHfpDisabledAsync(string deviceNameContains, bool disable, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(deviceNameContains))
            return false;

        // Экранируем одинарные кавычки для PowerShell-строки.
        var safeFilter = deviceNameContains.Replace("'", "''", StringComparison.Ordinal);
        var cmdlet = disable ? "Disable-PnpDevice" : "Enable-PnpDevice";
        var script =
            $"Get-PnpDevice | Where-Object {{ $_.FriendlyName -like '*{safeFilter}*' -and $_.FriendlyName -match 'Hands-Free|AG Audio|Headset' }} | {cmdlet} -Confirm:$false";

        var psi = new ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = $"-NoProfile -NonInteractive -WindowStyle Hidden -Command \"{script}\"",
            UseShellExecute = true,
            Verb = "runas"
        };

        try
        {
            using var proc = Process.Start(psi);
            if (proc is null)
                return false;

            await proc.WaitForExitAsync(cancellationToken);
            if (proc.ExitCode == 0)
            {
                HfpBlockMode = disable
                    ? HfpBlockMode.HardDeviceDisable
                    : (_softHfpGuardEnabled ? HfpBlockMode.SoftCoreAudio : HfpBlockMode.Off);
                return true;
            }

            return false;
        }
        catch
        {
            // Пользователь отменил UAC или ошибка запуска.
            return false;
        }
    }

    private bool SetDefaultForAllRoles(string endpointId)
    {
        try
        {
            _isRevertingDefault = true;

            if (_policyConfig is not null)
            {
                int hr1 = _policyConfig.SetDefaultEndpoint(endpointId, ERole.eConsole);
                int hr2 = _policyConfig.SetDefaultEndpoint(endpointId, ERole.eMultimedia);
                int hr3 = _policyConfig.SetDefaultEndpoint(endpointId, ERole.eCommunications);
                if (hr1 == 0 || hr2 == 0 || hr3 == 0)
                    return true;
            }

            if (_policyConfigVista is not null)
            {
                int hr1 = _policyConfigVista.SetDefaultEndpoint(endpointId, ERole.eConsole);
                int hr2 = _policyConfigVista.SetDefaultEndpoint(endpointId, ERole.eMultimedia);
                int hr3 = _policyConfigVista.SetDefaultEndpoint(endpointId, ERole.eCommunications);
                if (hr1 == 0 || hr2 == 0 || hr3 == 0)
                    return true;
            }

            return false;
        }
        catch
        {
            return false;
        }
        finally
        {
            _isRevertingDefault = false;
        }
    }

    private IReadOnlyList<AudioEndpointInfo> Enumerate(EDataFlow flow)
    {
        var result = new List<AudioEndpointInfo>();
        string? defaultId = GetDefaultEndpointId(flow, ERole.eConsole);

        if (_enumerator.EnumAudioEndpoints(flow, DeviceStateFlags.Active, out var collection) != 0 || collection is null)
            return result;

        try
        {
            collection.GetCount(out uint count);
            for (uint i = 0; i < count; i++)
            {
                if (collection.Item(i, out var device) != 0 || device is null)
                    continue;

                try
                {
                    device.GetId(out string id);
                    string name = GetFriendlyName(device);
                    result.Add(new AudioEndpointInfo(
                        Id: id,
                        FriendlyName: name,
                        IsCapture: flow == EDataFlow.eCapture,
                        IsDefault: string.Equals(id, defaultId, StringComparison.OrdinalIgnoreCase),
                        IsHandsFree: LooksLikeHandsFree(name)));
                }
                finally
                {
                    Marshal.ReleaseComObject(device);
                }
            }
        }
        finally
        {
            Marshal.ReleaseComObject(collection);
        }

        return result;
    }

    private string? GetDefaultEndpointId(EDataFlow flow, ERole role)
    {
        try
        {
            if (_enumerator.GetDefaultAudioEndpoint(flow, role, out var dev) == 0 && dev is not null)
            {
                try
                {
                    dev.GetId(out string id);
                    return id;
                }
                finally
                {
                    Marshal.ReleaseComObject(dev);
                }
            }
        }
        catch
        {
            // Нет устройства по умолчанию.
        }

        return null;
    }

    private bool IsHandsFreeEndpoint(string endpointId)
    {
        try
        {
            if (_enumerator.GetDevice(endpointId, out var dev) == 0 && dev is not null)
            {
                try
                {
                    return LooksLikeHandsFree(GetFriendlyName(dev));
                }
                finally
                {
                    Marshal.ReleaseComObject(dev);
                }
            }
        }
        catch
        {
            // Игнорируем недоступный endpoint.
        }

        return false;
    }

    private static string GetFriendlyName(IMMDevice device)
    {
        if (device.OpenPropertyStore(0, out var store) != 0 || store is null)
            return "Unknown Audio Device";

        try
        {
            var key = PropertyKey.PkeyDeviceFriendlyName;
            if (store.GetValue(ref key, out var pv) == 0)
            {
                try
                {
                    return pv.GetString() ?? "Unknown Audio Device";
                }
                finally
                {
                    Ole32.PropVariantClear(ref pv);
                }
            }
        }
        finally
        {
            Marshal.ReleaseComObject(store);
        }

        return "Unknown Audio Device";
    }

    public static bool LooksLikeHandsFree(string friendlyName) =>
        friendlyName.Contains("Hands-Free", StringComparison.OrdinalIgnoreCase)
        || friendlyName.Contains("AG Audio", StringComparison.OrdinalIgnoreCase)
        || friendlyName.Contains("Головной телефон", StringComparison.OrdinalIgnoreCase);

    void IMMNotificationClient.OnDefaultDeviceChanged(EDataFlow flow, ERole role, string pwstrDefaultDeviceId)
    {
        if (_isRevertingDefault || flow != EDataFlow.eCapture || string.IsNullOrWhiteSpace(pwstrDefaultDeviceId))
            return;

        string? preferred;
        lock (_guardLock)
        {
            if (!_softHfpGuardEnabled || string.IsNullOrWhiteSpace(_preferredCaptureId))
                return;
            preferred = _preferredCaptureId;
        }

        if (!string.Equals(pwstrDefaultDeviceId, preferred, StringComparison.OrdinalIgnoreCase)
            && IsHandsFreeEndpoint(pwstrDefaultDeviceId))
        {
            // Возвращаем выбранный микрофон ПК асинхронно, чтобы не блокировать COM-коллбэк Windows Audio.
            Task.Run(() => SetDefaultForAllRoles(preferred));
        }
    }

    void IMMNotificationClient.OnDeviceStateChanged(string pwstrDeviceId, DeviceStateFlags dwNewState) { }
    void IMMNotificationClient.OnDeviceAdded(string pwstrDeviceId) { }
    void IMMNotificationClient.OnDeviceRemoved(string pwstrDeviceId) { }
    void IMMNotificationClient.OnPropertyValueChanged(string pwstrDeviceId, PropertyKey key) { }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        try { _enumerator.UnregisterEndpointNotificationCallback(this); } catch { }
        Marshal.ReleaseComObject(_policyConfigObj);
        Marshal.ReleaseComObject(_enumerator);
    }
}
