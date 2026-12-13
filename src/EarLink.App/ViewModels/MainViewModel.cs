using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using EarLink.App.Services;
using EarLink.App.Themes;
using EarLink.Audio;
using EarLink.Bluetooth;
using EarLink.Bluetooth.Aap;
using EarLink.Core.Contracts;
using EarLink.Core.Models;
using EarLink.Core.Settings;
using EarLink.Core.State;

namespace EarLink.App.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged, IAsyncDisposable
{
    private readonly EarLinkStateStore _store = new();
    private readonly object _audioInitLock = new();
    private BleContinuityWatcher? _bleWatcher;
    private CoreAudioController? _audioController;
    private MediaAutoPauseService? _autoPause;
    private readonly IAapTransport _aapTransport = new NullAapTransport();
    private readonly AppSettingsService _settingsService = new();
    private string? _savedCaptureEndpointId;
    private bool _isLoadingSettings;
    private bool _settingsLoaded;

    private CoreAudioController AudioController
    {
        get
        {
            if (_audioController is not null) return _audioController;
            lock (_audioInitLock)
            {
                return _audioController ??= new CoreAudioController();
            }
        }
    }

    private bool _lastLidOpen;
    private byte _lastLidCounter;
    private DateTimeOffset _lastPopupUtc = DateTimeOffset.MinValue;

    public event PropertyChangedEventHandler? PropertyChanged;
    public event EventHandler? CaseOpenedTriggered;

    public ObservableCollection<AudioEndpointInfo> RenderEndpoints { get; } = [];
    public ObservableCollection<AudioEndpointInfo> CaptureEndpoints { get; } = [];

    private DeviceState _state = DeviceState.Initial;
    public DeviceState State
    {
        get => _state;
        private set
        {
            _state = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(DeviceTitle));
            OnPropertyChanged(nameof(DeviceSubtitle));
            OnPropertyChanged(nameof(ConnectionChipText));
            OnPropertyChanged(nameof(IsConnectedBadge));
            OnPropertyChanged(nameof(LeftPercent));
            OnPropertyChanged(nameof(RightPercent));
            OnPropertyChanged(nameof(CasePercent));
            OnPropertyChanged(nameof(LeftCharging));
            OnPropertyChanged(nameof(RightCharging));
            OnPropertyChanged(nameof(CaseCharging));
            OnPropertyChanged(nameof(EarStatusSummary));
            OnPropertyChanged(nameof(OverviewSubtitle));
            OnPropertyChanged(nameof(IsCaseLedAmber));
            OnPropertyChanged(nameof(AapAvailable));
            OnPropertyChanged(nameof(AapStatusBanner));
            OnPropertyChanged(nameof(TrayTooltip));
        }
    }

    public string DeviceTitle => State.IsBleVisible || State.IsAudioConnected
        ? State.DisplayName
        : "Поиск наушников…";

    public string DeviceSubtitle => State.Model switch
    {
        HeadphoneModel.AirPodsPro2UsbC => "Pro 2 (USB-C) • BLE Continuity",
        HeadphoneModel.AirPodsPro2Lightning => "Pro 2 (Lightning) • BLE Continuity",
        HeadphoneModel.AirPodsPro1 => "Pro • BLE Continuity",
        HeadphoneModel.AirPods3 => "Gen 3 • BLE Continuity",
        HeadphoneModel.AirPods4 or HeadphoneModel.AirPods4Anc => "Gen 4 • BLE Continuity",
        _ => State.IsAudioConnected ? "Аудиоподключение Windows" : "Откройте кейс рядом с ПК"
    };

    public string ConnectionChipText =>
        State.IsAudioConnected ? "Подключено"
        : State.IsBleVisible ? "Рядом (BLE)"
        : "Не в сети";

    public bool IsConnectedBadge => State.IsAudioConnected || State.IsBleVisible;

    private bool _isAirPodsDefaultOutput;
    public bool IsAirPodsDefaultOutput
    {
        get => _isAirPodsDefaultOutput;
        private set
        {
            if (_isAirPodsDefaultOutput == value) return;
            _isAirPodsDefaultOutput = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CasePopupActionText));
            OnPropertyChanged(nameof(OverviewSubtitle));
        }
    }

    public string CasePopupActionText => IsAirPodsDefaultOutput ? "Готово" : "Подключить";

    public string OverviewSubtitle =>
        IsAirPodsDefaultOutput ? "Подключено • Стереозвук активен"
        : State.IsAudioConnected ? "Подключено к ПК"
        : State.IsBleVisible ? EarStatusSummary
        : "Откройте кейс рядом с ПК";

    public bool IsCaseLedAmber => (CaseCharging && (CasePercent ?? 100) < 95) || (CasePercent is < 20);

    public int? LeftPercent => State.Battery.Left.Percent;
    public int? RightPercent => State.Battery.Right.Percent;
    public int? CasePercent => State.Battery.Case.Percent;
    public bool LeftCharging => State.Battery.Left.IsCharging;
    public bool RightCharging => State.Battery.Right.IsCharging;
    public bool CaseCharging => State.Battery.Case.IsCharging;

    public string EarStatusSummary
    {
        get
        {
            var e = State.EarDetection;
            if (e.BothInEar) return "Оба наушника в ушах";
            if (e.LeftInEar) return "Левый наушник в ухе";
            if (e.RightInEar) return "Правый наушник в ухе";
            if (e.BothInCase) return State.IsLidOpen ? "В кейсе • крышка открыта" : "В кейсе";
            return "Не в ушах";
        }
    }

    public bool AapAvailable => State.AapStatus == AapTransportStatus.Connected;

    public string AapStatusBanner => State.AapStatus == AapTransportStatus.Connected
        ? ""
        : "Управление режимами доступно при подключении моста AAP.";

    public string TrayTooltip
    {
        get
        {
            string l = LeftPercent.HasValue ? $"L:{LeftPercent}%" : "L:--";
            string r = RightPercent.HasValue ? $"R:{RightPercent}%" : "R:--";
            string c = CasePercent.HasValue ? $" C:{CasePercent}%" : "";
            return $"EarLink — {l} {r}{c}";
        }
    }

    private bool _autoPauseEnabled;
    public bool AutoPauseEnabled
    {
        get => _autoPauseEnabled;
        set
        {
            if (_autoPauseEnabled == value) return;
            _autoPauseEnabled = value;
            if (_autoPause is not null)
                _autoPause.IsEnabled = value;
            OnPropertyChanged();
            PersistSettings();
        }
    }

    private bool _casePopupEnabled = true;
    public bool CasePopupEnabled
    {
        get => _casePopupEnabled;
        set
        {
            if (_casePopupEnabled == value) return;
            _casePopupEnabled = value;
            OnPropertyChanged();
            PersistSettings();
        }
    }

    private bool _softHfpGuardEnabled = true;
    public bool SoftHfpGuardEnabled
    {
        get => _softHfpGuardEnabled;
        set
        {
            if (_softHfpGuardEnabled == value) return;
            _softHfpGuardEnabled = value;
            AudioController.ConfigureSoftHfpGuard(value, SelectedPcMic?.Id);
            OnPropertyChanged();
            PersistSettings();
        }
    }

    private bool _hardHfpDisabled;
    public bool HardHfpDisabled
    {
        get => _hardHfpDisabled;
        set
        {
            if (_hardHfpDisabled == value) return;
            _ = ToggleHardHfpAsync(value);
        }
    }

    private AudioEndpointInfo? _selectedPcMic;
    public AudioEndpointInfo? SelectedPcMic
    {
        get => _selectedPcMic;
        set
        {
            if (_selectedPcMic == value) return;
            _selectedPcMic = value;
            _savedCaptureEndpointId = value?.Id;
            if (SoftHfpGuardEnabled && value is not null)
                AudioController.ConfigureSoftHfpGuard(true, value.Id);
            OnPropertyChanged();
            PersistSettings();
        }
    }

    private bool _isDarkTheme = true;
    public bool IsDarkTheme
    {
        get => _isDarkTheme;
        set
        {
            if (_isDarkTheme == value) return;
            _isDarkTheme = value;
            ThemeManager.ApplyTheme(value);
            OnPropertyChanged();
            PersistSettings();
        }
    }

    private bool _autostartEnabled;
    public bool AutostartEnabled
    {
        get => _autostartEnabled;
        set
        {
            if (_autostartEnabled == value) return;
            if (AutostartService.SetEnabled(value))
            {
                _autostartEnabled = value;
                OnPropertyChanged();
            }
        }
    }

    private bool _startMenuShortcutEnabled;
    public bool StartMenuShortcutEnabled
    {
        get => _startMenuShortcutEnabled;
        set
        {
            if (_startMenuShortcutEnabled == value) return;
            if (StartMenuShortcutService.SetEnabled(value))
            {
                _startMenuShortcutEnabled = value;
                OnPropertyChanged();
            }
        }
    }

    private string _activeOutputName = "Выход Windows";
    public string ActiveOutputName
    {
        get => _activeOutputName;
        private set { _activeOutputName = value; OnPropertyChanged(); }
    }

    public void LoadThemeAndSettingsSync()
    {
        if (_settingsLoaded) return;
        _settingsLoaded = true;
        _isLoadingSettings = true;
        try
        {
            var s = _settingsService.Load();
            _isDarkTheme = s.IsDarkTheme;
            ThemeManager.ApplyTheme(_isDarkTheme);
            _autoPauseEnabled = AapAvailable && s.AutoPauseEnabled;
            _casePopupEnabled = s.CasePopupEnabled;
            _softHfpGuardEnabled = s.SoftHfpGuardEnabled;
            _savedCaptureEndpointId = s.PreferredCaptureEndpointId;

            OnPropertyChanged(nameof(IsDarkTheme));
            OnPropertyChanged(nameof(AutoPauseEnabled));
            OnPropertyChanged(nameof(CasePopupEnabled));
            OnPropertyChanged(nameof(SoftHfpGuardEnabled));
        }
        finally
        {
            _isLoadingSettings = false;
        }
    }

    public void Start()
    {
        LoadThemeAndSettingsSync();

        _store.StateChanged += (_, updated) =>
        {
            System.Windows.Application.Current?.Dispatcher.BeginInvoke(() => State = updated);
        };

        _store.UpdateAapStatus(_aapTransport.Status, _aapTransport.StatusDetail);

        // Тяжёлую инициализацию (COM Core Audio, ярлык «Пуск», реестр, WinRT BLE и SMTC) уводим с UI-потока.
        _ = Task.Run(() =>
        {
            StartMenuShortcutService.EnsureShortcutForCurrentExe();
            bool autostart = AutostartService.IsEnabled();
            bool shortcut = StartMenuShortcutService.Exists();

            var renders = AudioController.GetRenderEndpoints();
            var captures = AudioController.GetCaptureEndpoints();

            System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
            {
                _autostartEnabled = autostart;
                _startMenuShortcutEnabled = shortcut;
                OnPropertyChanged(nameof(AutostartEnabled));
                OnPropertyChanged(nameof(StartMenuShortcutEnabled));
                ApplyAudioEndpoints(renders, captures);
            });

            var watcher = new BleContinuityWatcher(minRssiFallback: -88);
            watcher.SnapshotReceived += OnBleSnapshotReceived;
            _bleWatcher = watcher;
            watcher.Start();

            if (_autoPauseEnabled)
            {
                _autoPause = new MediaAutoPauseService { IsEnabled = true };
                _ = _autoPause.InitializeAsync();
            }
        });
    }

    private void PersistSettings()
    {
        if (_isLoadingSettings)
            return;

        _settingsService.Save(new EarLinkSettings(
            IsDarkTheme: _isDarkTheme,
            AutoPauseEnabled: _autoPauseEnabled,
            CasePopupEnabled: _casePopupEnabled,
            SoftHfpGuardEnabled: _softHfpGuardEnabled,
            PreferredCaptureEndpointId: _savedCaptureEndpointId));
    }

    public void RefreshAudioEndpoints()
    {
        var renders = AudioController.GetRenderEndpoints();
        var captures = AudioController.GetCaptureEndpoints();
        ApplyAudioEndpoints(renders, captures);
    }

    private void ApplyAudioEndpoints(IReadOnlyList<AudioEndpointInfo> renders, IReadOnlyList<AudioEndpointInfo> captures)
    {
        RenderEndpoints.Clear();
        foreach (var ep in renders) RenderEndpoints.Add(ep);

        CaptureEndpoints.Clear();
        foreach (var ep in captures.Where(c => !c.IsHandsFree))
            CaptureEndpoints.Add(ep);

        var activeRender = renders.FirstOrDefault(r => r.IsDefault);
        ActiveOutputName = activeRender?.FriendlyName ?? "Аудиовыход не выбран";

        var airpodsRender = renders.FirstOrDefault(r =>
            r.FriendlyName.Contains("AirPods", StringComparison.OrdinalIgnoreCase) && !r.IsHandsFree);

        IsAirPodsDefaultOutput = activeRender is not null && airpodsRender is not null &&
            string.Equals(activeRender.Id, airpodsRender.Id, StringComparison.OrdinalIgnoreCase);

        if (airpodsRender is not null)
        {
            _store.UpdateAudioConnected(true, CleanDeviceName(airpodsRender.FriendlyName));
        }

        if (SelectedPcMic is null)
        {
            _isLoadingSettings = true;
            try
            {
                SelectedPcMic =
                    CaptureEndpoints.FirstOrDefault(c => string.Equals(c.Id, _savedCaptureEndpointId, StringComparison.OrdinalIgnoreCase))
                    ?? CaptureEndpoints.FirstOrDefault(c => c.IsDefault)
                    ?? CaptureEndpoints.FirstOrDefault();
            }
            finally
            {
                _isLoadingSettings = false;
            }
        }
    }

    public async Task<bool> ConnectAndSwitchAudioAsync()
    {
        RefreshAudioEndpoints();
        var target = FindAirPodsRenderEndpoint();

        // Если наушники сейчас отключены (подключены к iPhone/другому устройству) — инициируем BT A2DP reconnect!
        if (target is null)
        {
            bool reconnected = await Task.Run(() => BluetoothAudioConnector.TryReconnect("AirPods"));
            if (!reconnected)
                return false;

            // Ждём до 6 секунд, пока Windows поднимет A2DP-аудиовыход после подключения Bluetooth.
            for (int i = 0; i < 15; i++)
            {
                await Task.Delay(400);
                RefreshAudioEndpoints();
                target = FindAirPodsRenderEndpoint();
                if (target is not null)
                    break;
            }
        }

        if (target is null)
            return false;

        bool ok = AudioController.SetDefaultRenderEndpoint(target.Id);
        RefreshAudioEndpoints();
        return ok;
    }

    public bool SwitchAudioToHeadphones()
    {
        _ = ConnectAndSwitchAudioAsync();
        return true;
    }

    private AudioEndpointInfo? FindAirPodsRenderEndpoint() =>
        RenderEndpoints.FirstOrDefault(r =>
            r.FriendlyName.Contains("AirPods", StringComparison.OrdinalIgnoreCase) && !r.IsHandsFree);

    public bool SwitchAudioToEndpoint(string endpointId)
    {
        bool ok = AudioController.SetDefaultRenderEndpoint(endpointId);
        RefreshAudioEndpoints();
        return ok;
    }

    public Task SetNoiseControlAsync(NoiseControlMode mode) =>
        _aapTransport.SetNoiseControlAsync(mode);

    private async Task ToggleHardHfpAsync(bool disable)
    {
        string filter = State.DisplayName.Contains("AirPods", StringComparison.OrdinalIgnoreCase)
            ? "AirPods"
            : State.DisplayName;

        bool ok = await AudioController.SetHardHfpDisabledAsync(filter, disable);
        if (ok)
        {
            _hardHfpDisabled = disable;
            OnPropertyChanged(nameof(HardHfpDisabled));
            RefreshAudioEndpoints();
        }
        else
        {
            // Откатываем состояние тумблера в UI, если пользователь отменил UAC.
            OnPropertyChanged(nameof(HardHfpDisabled));
        }
    }

    private void OnBleSnapshotReceived(object? sender, BleContinuitySnapshot snap)
    {
        string? name = State.DisplayName == DeviceState.Initial.DisplayName
            ? "AirPods Pro 2"
            : null;

        _store.ApplyBleSnapshot(snap, displayName: name);

        // Автопауза при снятии/надевании наушника.
        if (_autoPauseEnabled && _autoPause is not null)
        {
            _ = _autoPause.HandleEarStateAsync(snap.EarDetection);
        }

        // Триггер всплывающей карточки при реальном открытии крышки кейса.
        bool lidJustOpened = snap.Battery.Case.IsAvailable && snap.IsLidOpen &&
                             (!_lastLidOpen || snap.LidOpenCounter != _lastLidCounter);

        _lastLidOpen = snap.IsLidOpen;
        _lastLidCounter = snap.LidOpenCounter;

        if (lidJustOpened && _casePopupEnabled && (DateTimeOffset.UtcNow - _lastPopupUtc) > TimeSpan.FromSeconds(5))
        {
            _lastPopupUtc = DateTimeOffset.UtcNow;
            System.Windows.Application.Current?.Dispatcher.BeginInvoke(() => CaseOpenedTriggered?.Invoke(this, EventArgs.Empty));
        }
    }

    private static string CleanDeviceName(string endpointName)
    {
        // "Наушники (AirPods Pro - Find My)" -> "AirPods Pro"
        int open = endpointName.IndexOf('(');
        int close = endpointName.LastIndexOf(')');
        string inner = open >= 0 && close > open
            ? endpointName.Substring(open + 1, close - open - 1)
            : endpointName;

        return inner.Replace(" - Find My", "", StringComparison.OrdinalIgnoreCase).Trim();
    }

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    public async ValueTask DisposeAsync()
    {
        if (_bleWatcher is not null)
        {
            _bleWatcher.SnapshotReceived -= OnBleSnapshotReceived;
            await _bleWatcher.DisposeAsync();
        }
        await _aapTransport.DisposeAsync();
        _audioController?.Dispose();
    }
}
