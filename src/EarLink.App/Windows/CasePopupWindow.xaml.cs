using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using EarLink.App.Services;
using EarLink.App.ViewModels;

namespace EarLink.App.Windows;

public partial class CasePopupWindow : Window
{
    private readonly MainViewModel _vm;
    private readonly DispatcherTimer _autoHideTimer;
    private bool _isHiding;

    public CasePopupWindow(MainViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;

        _autoHideTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(7) };
        _autoHideTimer.Tick += (_, _) =>
        {
            if (IsMouseOver)
                return;

            _autoHideTimer.Stop();
            HideAnimated();
        };

        MouseEnter += (_, _) => _autoHideTimer.Stop();
        MouseLeave += (_, _) =>
        {
            if (IsVisible && !_isHiding)
            {
                _autoHideTimer.Stop();
                _autoHideTimer.Start();
            }
        };
    }

    public void ShowPopup(bool ignoreFullscreenCheck = false)
    {
        if (!ignoreFullscreenCheck && FullscreenDetector.IsFullscreenBusy())
            return;

        _isHiding = false;

        CardRoot.Opacity = 0;
        CardSlide.Y = 18;
        CardScale.ScaleX = 0.96;
        CardScale.ScaleY = 0.96;

        Show();
        UpdateLayout();

        var workArea = SystemParameters.WorkArea;
        Left = workArea.Right - ActualWidth - 10;
        Top = workArea.Bottom - ActualHeight - 10;

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var duration = TimeSpan.FromMilliseconds(210);
        CardRoot.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, duration) { EasingFunction = ease });
        CardSlide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(18, 0, duration) { EasingFunction = ease });
        CardScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.96, 1.0, duration) { EasingFunction = ease });
        CardScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.96, 1.0, duration) { EasingFunction = ease });

        _autoHideTimer.Stop();
        _autoHideTimer.Start();
    }

    private void HideAnimated()
    {
        if (_isHiding || !IsVisible)
            return;

        _isHiding = true;
        var duration = TimeSpan.FromMilliseconds(150);
        var fadeOut = new DoubleAnimation(1, 0, duration)
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
        };
        fadeOut.Completed += (_, _) =>
        {
            if (_isHiding)
            {
                Hide();
                _isHiding = false;
            }
        };
        CardRoot.BeginAnimation(OpacityProperty, fadeOut);
        CardSlide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, 10, duration));
    }

    private void PrimaryAction_Click(object sender, RoutedEventArgs e)
    {
        if (!_vm.IsAirPodsDefaultOutput)
            _vm.SwitchAudioToHeadphones();

        _autoHideTimer.Stop();
        HideAnimated();
    }

    private void Dismiss_Click(object sender, RoutedEventArgs e)
    {
        _autoHideTimer.Stop();
        HideAnimated();
    }
}
