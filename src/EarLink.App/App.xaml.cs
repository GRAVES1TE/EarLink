using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using EarLink.App.Services;
using EarLink.App.ViewModels;
using EarLink.App.Windows;
using Microsoft.Win32;

namespace EarLink.App;

public partial class App : System.Windows.Application
{
    private MainViewModel? _viewModel;
    private TrayIconManager? _trayIcon;
    private TrayFlyoutWindow? _flyout;
    private CasePopupWindow? _casePopup;
    private MainWindow? _mainWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        if (e.Args.Any(a => string.Equals(a, "--uninstall", StringComparison.OrdinalIgnoreCase)))
        {
            RunUninstall();
            Shutdown(0);
            return;
        }

        DispatcherUnhandledException += (_, exArgs) =>
        {
            LogError(exArgs.Exception);
        };
        AppDomain.CurrentDomain.UnhandledException += (_, exArgs) =>
        {
            if (exArgs.ExceptionObject is Exception ex) LogError(ex);
        };

        try
        {
            base.OnStartup(e);

            _viewModel = new MainViewModel();
            _viewModel.LoadThemeAndSettingsSync();

            _mainWindow = new MainWindow(_viewModel);
            MainWindow = _mainWindow;
            _mainWindow.PreviewCasePopupRequested += (_, _) => GetOrCreateCasePopup().ShowPopup(ignoreFullscreenCheck: true);
            _viewModel.CaseOpenedTriggered += (_, _) => GetOrCreateCasePopup().ShowPopup(ignoreFullscreenCheck: false);

            // Показываем главное окно сразу — без ожидания WinForms трея, COM Core Audio, WinRT BLE и парсинга вторичных окон.
            ShowMainWindow();

            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, InitializeAfterWindowShown);
        }
        catch (Exception ex)
        {
            LogError(ex);
            Shutdown(1);
        }
    }

    private void InitializeAfterWindowShown()
    {
        if (_viewModel is null) return;

        _trayIcon = new TrayIconManager();
        _trayIcon.LeftClicked += (_, _) => GetOrCreateFlyout().ToggleNearTray();
        _trayIcon.OpenSettingsRequested += (_, _) => ShowMainWindow();
        _trayIcon.ShowCasePopupRequested += (_, _) => GetOrCreateCasePopup().ShowPopup(ignoreFullscreenCheck: true);
        _trayIcon.ToggleThemeRequested += (_, _) => _viewModel.IsDarkTheme = !_viewModel.IsDarkTheme;
        _trayIcon.ExitRequested += async (_, _) => await ExitApplicationAsync();

        _viewModel.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(MainViewModel.State) && _trayIcon is not null)
            {
                int? minEar = (_viewModel.LeftPercent, _viewModel.RightPercent) switch
                {
                    (int l, int r) => Math.Min(l, r),
                    (int l, null) => l,
                    (null, int r) => r,
                    _ => _viewModel.CasePercent
                };
                _trayIcon.UpdateBattery(minEar, _viewModel.TrayTooltip);
            }
        };

        _viewModel.Start();
    }

    private TrayFlyoutWindow GetOrCreateFlyout()
    {
        if (_flyout is null)
        {
            _flyout = new TrayFlyoutWindow(_viewModel!);
            _flyout.OpenSettingsRequested += (_, _) => ShowMainWindow();
        }
        return _flyout;
    }

    private CasePopupWindow GetOrCreateCasePopup()
    {
        _casePopup ??= new CasePopupWindow(_viewModel!);
        return _casePopup;
    }

    private static void RunUninstall()
    {
        var answer = System.Windows.MessageBox.Show(
            "Удалить EarLink и все его ярлыки с компьютера?",
            "Удаление EarLink",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (answer != MessageBoxResult.Yes)
            return;

        string? exePath = Environment.ProcessPath;
        string? installDir = Path.GetDirectoryName(exePath);
        int currentPid = Environment.ProcessId;

        foreach (var proc in Process.GetProcessesByName("EarLink"))
        {
            try
            {
                if (proc.Id != currentPid)
                {
                    proc.Kill();
                    proc.WaitForExit(3000);
                }
            }
            catch { }
            finally
            {
                proc.Dispose();
            }
        }

        AutostartService.SetEnabled(false);
        StartMenuShortcutService.Remove();

        try
        {
            string desktopLnk = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                "EarLink.lnk");
            if (File.Exists(desktopLnk))
                File.Delete(desktopLnk);
        }
        catch { }

        try
        {
            Registry.CurrentUser.DeleteSubKeyTree(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\EarLink", throwOnMissingSubKey: false);
        }
        catch { }

        if (!string.IsNullOrWhiteSpace(installDir) && Directory.Exists(installDir))
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = $"/c ping 127.0.0.1 -n 2 >nul & rmdir /s /q \"{installDir}\"",
                    WindowStyle = ProcessWindowStyle.Hidden,
                    CreateNoWindow = true,
                    UseShellExecute = false
                });
            }
            catch { }
        }
    }

    private static void LogError(Exception ex)
    {
        try
        {
            var dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EarLink");
            System.IO.Directory.CreateDirectory(dir);
            System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "crash.log"), $"[{DateTime.Now:O}]\n{ex}\n\n");
        }
        catch { }
    }

    private void ShowMainWindow()
    {
        if (_mainWindow is null) return;
        _mainWindow.WindowState = WindowState.Normal;
        if (!_mainWindow.IsVisible)
            _mainWindow.Show();
        _mainWindow.Activate();
    }

    private async Task ExitApplicationAsync()
    {
        _trayIcon?.Dispose();
        if (_mainWindow is not null)
        {
            _mainWindow.AllowClose = true;
            _mainWindow.Close();
        }
        _flyout?.Close();
        _casePopup?.Close();

        if (_viewModel is not null)
            await _viewModel.DisposeAsync();

        Shutdown();
    }
}
