using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Forms;

namespace EarLink.Installer;

public partial class MainWindow : Window
{
    private const int DwmwaWindowCornerPreference = 33;
    private const int DwmwcpRound = 2;

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(nint hwnd, int attr, ref int attrValue, int attrSize);

    private enum InstallerStage { Ready, Installing, Completed, Failed }

    private InstallerStage _stage = InstallerStage.Ready;
    private string _installDir = InstallEngine.DefaultInstallDir;
    private string? _installedExePath;

    public MainWindow()
    {
        InitializeComponent();
        InstallPathText.Text = _installDir;
        InstallPathText.ToolTip = _installDir;
        SourceInitialized += OnSourceInitialized;
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        try
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            int preference = DwmwcpRound;
            DwmSetWindowAttribute(hwnd, DwmwaWindowCornerPreference, ref preference, sizeof(int));
        }
        catch { }
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        if (_stage == InstallerStage.Installing)
            return;
        Close();
    }

    private void BrowseFolder_Click(object sender, RoutedEventArgs e)
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "Выберите папку для установки EarLink",
            SelectedPath = _installDir,
            ShowNewFolderButton = true
        };

        if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK && !string.IsNullOrWhiteSpace(dialog.SelectedPath))
        {
            string chosen = dialog.SelectedPath.TrimEnd(Path.DirectorySeparatorChar);
            if (!chosen.EndsWith("EarLink", StringComparison.OrdinalIgnoreCase) &&
                !chosen.EndsWith("App", StringComparison.OrdinalIgnoreCase))
            {
                chosen = Path.Combine(chosen, "EarLink");
            }

            _installDir = chosen;
            InstallPathText.Text = _installDir;
            InstallPathText.ToolTip = _installDir;
        }
    }

    private async void ActionButton_Click(object sender, RoutedEventArgs e)
    {
        if (_stage == InstallerStage.Completed)
        {
            LaunchInstalledAppAndClose();
            return;
        }

        if (_stage == InstallerStage.Installing)
            return;

        await StartInstallAsync();
    }

    private async Task StartInstallAsync()
    {
        _stage = InstallerStage.Installing;
        OptionsPanel.Visibility = Visibility.Collapsed;
        ProgressPanel.Visibility = Visibility.Visible;
        ErrorText.Visibility = Visibility.Collapsed;
        ActionButton.IsEnabled = false;
        ActionButton.Content = "Установка…";
        CloseBtn.IsEnabled = false;
        HeroIllustration.LedIsAmber = true;
        HeadlineText.Text = "Установка EarLink";
        SubheadText.Text = "Копируем файлы и настраиваем быстрый запуск";

        var options = new InstallOptions(
            _installDir,
            DesktopShortcutCheck.IsChecked == true,
            AutostartCheck.IsChecked == true);

        var progress = new Progress<(int Percent, string Status)>(update =>
        {
            ProgressStatusText.Text = update.Status;
            ProgressPercentText.Text = $"{update.Percent} %";
            int clamped = Math.Max(0, Math.Min(100, update.Percent));
            double trackWidth = Math.Max(0, ProgressPanel.ActualWidth - 40);
            ProgressFill.Width = trackWidth * clamped / 100.0;
        });

        try
        {
            _installedExePath = await InstallEngine.InstallAsync(options, progress);
            _stage = InstallerStage.Completed;
            HeroIllustration.LedIsAmber = false;
            HeadlineText.Text = "EarLink установлен";
            SubheadText.Text = "Всё готово к работе. Запустить приложение прямо сейчас?";
            ActionButton.Content = "Открыть EarLink";
            ActionButton.IsEnabled = true;
            CloseBtn.IsEnabled = true;
        }
        catch (Exception ex)
        {
            _stage = InstallerStage.Failed;
            HeroIllustration.LedIsAmber = true;
            HeadlineText.Text = "Ошибка установки";
            SubheadText.Text = "Не удалось завершить установку";
            ErrorText.Text = ex.Message;
            ErrorText.Visibility = Visibility.Visible;
            ActionButton.Content = "Повторить";
            ActionButton.IsEnabled = true;
            CloseBtn.IsEnabled = true;
        }
    }

    private void LaunchInstalledAppAndClose()
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(_installedExePath) && File.Exists(_installedExePath))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = _installedExePath,
                    WorkingDirectory = Path.GetDirectoryName(_installedExePath) ?? string.Empty,
                    UseShellExecute = true
                });
            }
        }
        catch { }

        Close();
    }
}
