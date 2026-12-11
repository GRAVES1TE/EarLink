using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using EarLink.App.ViewModels;

namespace EarLink.App;

public partial class MainWindow : Window
{
    private const int DwmwaWindowCornerPreference = 33;
    private const int DwmwcpRound = 2;

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(nint hwnd, int attr, ref int attrValue, int attrSize);

    private readonly MainViewModel _vm;
    public event EventHandler? PreviewCasePopupRequested;
    public bool AllowClose { get; set; }

    public MainWindow(MainViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        OverviewModeBar.ModeSelected += (_, mode) => _ = _vm.SetNoiseControlAsync(mode);
        AncModeBar.ModeSelected += (_, mode) => _ = _vm.SetNoiseControlAsync(mode);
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

    private void Maximize_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!AllowClose)
        {
            e.Cancel = true;
            Hide();
            return;
        }

        base.OnClosing(e);
    }

    private void Nav_Checked(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded)
            return;

        UIElement? active = null;
        PageOverview.Visibility = NavOverview.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PageAnc.Visibility = NavAnc.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PageAudio.Visibility = NavAudio.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PageGestures.Visibility = NavGestures.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PageSystem.Visibility = NavSystem.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;

        if (NavOverview.IsChecked == true) active = PageOverview;
        else if (NavAnc.IsChecked == true) active = PageAnc;
        else if (NavAudio.IsChecked == true) active = PageAudio;
        else if (NavGestures.IsChecked == true) active = PageGestures;
        else if (NavSystem.IsChecked == true) active = PageSystem;

        if (active is not null)
            AnimatePageIn(active);
    }

    private static void AnimatePageIn(UIElement page)
    {
        var transform = new TranslateTransform(0, 8);
        page.RenderTransform = transform;
        page.Opacity = 0;

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var duration = TimeSpan.FromMilliseconds(160);
        page.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, duration) { EasingFunction = ease });
        transform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(8, 0, duration) { EasingFunction = ease });
    }

    private void SwitchAudio_Click(object sender, RoutedEventArgs e) => _vm.SwitchAudioToHeadphones();
    private void RefreshAudio_Click(object sender, RoutedEventArgs e) => _vm.RefreshAudioEndpoints();
    private void PreviewCasePopup_Click(object sender, RoutedEventArgs e) => PreviewCasePopupRequested?.Invoke(this, EventArgs.Empty);
}
