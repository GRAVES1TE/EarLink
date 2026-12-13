using System.Windows;
using System.Windows.Media;
using WpfBrush = System.Windows.Media.Brush;
using WpfColor = System.Windows.Media.Color;
using WpfPoint = System.Windows.Point;
using WpfUserControl = System.Windows.Controls.UserControl;

namespace EarLink.App.Controls;

public partial class HeadphonesIllustration : WpfUserControl
{
    public static readonly DependencyProperty LedIsAmberProperty = DependencyProperty.Register(
        nameof(LedIsAmber),
        typeof(bool),
        typeof(HeadphonesIllustration),
        new PropertyMetadata(false, OnLedColorChanged));

    public static readonly DependencyProperty IsCompactProperty = DependencyProperty.Register(
        nameof(IsCompact),
        typeof(bool),
        typeof(HeadphonesIllustration),
        new PropertyMetadata(false));

    private static readonly WpfBrush GreenCoreBrush = FreezeBrush(new SolidColorBrush(WpfColor.FromRgb(0x28, 0xCD, 0x56)));
    private static readonly WpfBrush GreenPinpointBrush = FreezeBrush(new SolidColorBrush(WpfColor.FromRgb(0x6C, 0xF5, 0x92)));
    private static readonly WpfBrush GreenHaloBrush = CreateHaloBrush(WpfColor.FromArgb(0x36, 0x28, 0xCD, 0x56), WpfColor.FromArgb(0x00, 0x28, 0xCD, 0x56));

    private static readonly WpfBrush AmberCoreBrush = FreezeBrush(new SolidColorBrush(WpfColor.FromRgb(0xFF, 0x95, 0x00)));
    private static readonly WpfBrush AmberPinpointBrush = FreezeBrush(new SolidColorBrush(WpfColor.FromRgb(0xFF, 0xC9, 0x66)));
    private static readonly WpfBrush AmberHaloBrush = CreateHaloBrush(WpfColor.FromArgb(0x36, 0xFF, 0x95, 0x00), WpfColor.FromArgb(0x00, 0xFF, 0x95, 0x00));

    public bool LedIsAmber
    {
        get => (bool)GetValue(LedIsAmberProperty);
        set => SetValue(LedIsAmberProperty, value);
    }

    public bool IsCompact
    {
        get => (bool)GetValue(IsCompactProperty);
        set => SetValue(IsCompactProperty, value);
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

    private static WpfBrush FreezeBrush(WpfBrush brush)
    {
        brush.Freeze();
        return brush;
    }

    private static WpfBrush CreateHaloBrush(WpfColor center, WpfColor edge)
    {
        var brush = new RadialGradientBrush(center, edge)
        {
            GradientOrigin = new WpfPoint(0.5, 0.5),
            Center = new WpfPoint(0.5, 0.5),
            RadiusX = 0.5,
            RadiusY = 0.5
        };
        brush.Freeze();
        return brush;
    }
}
