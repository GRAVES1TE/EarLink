using System.Windows;
using System.Windows.Media.Animation;
using EarLink.App.ViewModels;

namespace EarLink.App.Windows;

public partial class TrayFlyoutWindow : Window
{
    private readonly MainViewModel _vm;
    public event EventHandler? OpenSettingsRequested;

    public TrayFlyoutWindow(MainViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        FlyoutModeBar.ModeSelected += (_, mode) => _ = _vm.SetNoiseControlAsync(mode);
        Deactivated += (_, _) => Hide();
    }

    public void ToggleNearTray()
    {
        if (IsVisible)
        {
            Hide();
            return;
        }

        _vm.RefreshAudioEndpoints();
        CardRoot.Opacity = 0;
        CardSlide.Y = 14;
        Show();
        UpdateLayout();

        var workArea = SystemParameters.WorkArea;
        Left = workArea.Right - ActualWidth - 4;
        Top = workArea.Bottom - ActualHeight - 4;
        Activate();

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var duration = TimeSpan.FromMilliseconds(180);
        CardRoot.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, duration) { EasingFunction = ease });
        CardSlide.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty, new DoubleAnimation(14, 0, duration) { EasingFunction = ease });
    }

    private void SwitchAudio_Click(object sender, RoutedEventArgs e) => _vm.SwitchAudioToHeadphones();

    private void OpenSettings_Click(object sender, RoutedEventArgs e)
    {
        Hide();
        OpenSettingsRequested?.Invoke(this, EventArgs.Empty);
    }
}
