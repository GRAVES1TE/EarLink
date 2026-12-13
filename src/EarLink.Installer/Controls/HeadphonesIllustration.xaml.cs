using System.Windows;
using System.Windows.Media;

namespace EarLink.Installer.Controls;

public partial class HeadphonesIllustration : System.Windows.Controls.UserControl
{
    public static readonly DependencyProperty LedIsAmberProperty = DependencyProperty.Register(
        nameof(LedIsAmber),
        typeof(bool),
        typeof(HeadphonesIllustration),
        new PropertyMetadata(false, OnLedColorChanged));

    private static readonly System.Windows.Media.Brush GreenCoreBrush = FreezeBrush(new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x28, 0xCD, 0x56)));
    private static readonly System.Windows.Media.Brush GreenPinpointBrush = FreezeBrush(new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x6C, 0xF5, 0x92)));
    private static readonly System.Windows.Media.Brush GreenHaloBrush = CreateHaloBrush(System.Windows.Media.Color.FromArgb(0x36, 0x28, 0xCD, 0x56), System.Windows.Media.Color.FromArgb(0x00, 0x28, 0xCD, 0x56));

    private static readonly System.Windows.Media.Brush AmberCoreBrush = FreezeBrush(new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xFF, 0x95, 0x00)));
    private static readonly System.Windows.Media.Brush AmberPinpointBrush = FreezeBrush(new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xFF, 0xC9, 0x66)));
    private static readonly System.Windows.Media.Brush AmberHaloBrush = CreateHaloBrush(System.Windows.Media.Color.FromArgb(0x36, 0xFF, 0x95, 0x00), System.Windows.Media.Color.FromArgb(0x00, 0xFF, 0x95, 0x00));

    public bool LedIsAmber
    {
        get => (bool)GetValue(LedIsAmberProperty);
        set => SetValue(LedIsAmberProperty, value);
    }

    public HeadphonesIllustration()
    {
        InitializeComponent();
        ApplyLedState(LedIsAmber);
    }

    private static void OnLedColorChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is HeadphonesIllustration ctrl)
            ctrl.ApplyLedState((bool)e.NewValue);
    }

    private void ApplyLedState(bool isAmber)
    {
        LedHalo.Fill = isAmber ? AmberHaloBrush : GreenHaloBrush;
        LedCore.Fill = isAmber ? AmberCoreBrush : GreenCoreBrush;
        LedPinpoint.Fill = isAmber ? AmberPinpointBrush : GreenPinpointBrush;
    }

    private static System.Windows.Media.Brush FreezeBrush(System.Windows.Media.Brush brush)
    {
        brush.Freeze();
        return brush;
    }

    private static System.Windows.Media.Brush CreateHaloBrush(System.Windows.Media.Color center, System.Windows.Media.Color edge)
    {
        var brush = new RadialGradientBrush(center, edge)
        {
            GradientOrigin = new System.Windows.Point(0.5, 0.5),
            Center = new System.Windows.Point(0.5, 0.5),
            RadiusX = 0.5,
            RadiusY = 0.5
        };
        brush.Freeze();
        return brush;
    }
}
