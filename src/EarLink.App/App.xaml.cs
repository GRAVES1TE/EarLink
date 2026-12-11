using System.Windows;
using EarLink.App.Services;
using EarLink.App.ViewModels;
using EarLink.App.Windows;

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
            _mainWindow = new MainWindow(_viewModel);
            MainWindow = _mainWindow;
            _flyout = new TrayFlyoutWindow(_viewModel);
            _casePopup = new CasePopupWindow(_viewModel);
            _trayIcon = new TrayIconManager();

            _trayIcon.LeftClicked += (_, _) => _flyout.ToggleNearTray();
            _trayIcon.OpenSettingsRequested += (_, _) => ShowMainWindow();
            _trayIcon.ShowCasePopupRequested += (_, _) => _casePopup.ShowPopup(ignoreFullscreenCheck: true);
            _trayIcon.ToggleThemeRequested += (_, _) => _viewModel.IsDarkTheme = !_viewModel.IsDarkTheme;
            _trayIcon.ExitRequested += async (_, _) => await ExitApplicationAsync();

            _flyout.OpenSettingsRequested += (_, _) => ShowMainWindow();
            _mainWindow.PreviewCasePopupRequested += (_, _) => _casePopup.ShowPopup(ignoreFullscreenCheck: true);
            _viewModel.CaseOpenedTriggered += (_, _) => _casePopup.ShowPopup(ignoreFullscreenCheck: false);

            _viewModel.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(MainViewModel.State))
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
            ShowMainWindow();
        }
        catch (Exception ex)
        {
            LogError(ex);
            Shutdown(1);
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
        if (!_mainWindow.IsVisible)
            _mainWindow.Show();
        if (_mainWindow.WindowState == WindowState.Minimized)
            _mainWindow.WindowState = WindowState.Normal;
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
