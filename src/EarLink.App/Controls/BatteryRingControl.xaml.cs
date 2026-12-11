using System.Windows;
using System.Windows.Media;

namespace EarLink.App.Controls;

public partial class BatteryRingControl : System.Windows.Controls.UserControl
{
    public static readonly DependencyProperty LabelProperty =
        DependencyProperty.Register(nameof(Label), typeof(string), typeof(BatteryRingControl),
            new PropertyMetadata("", OnVisualPropertyChanged));

    public static readonly DependencyProperty PercentProperty =
        DependencyProperty.Register(nameof(Percent), typeof(int?), typeof(BatteryRingControl),
            new PropertyMetadata(null, OnVisualPropertyChanged));

    public static readonly DependencyProperty IsChargingProperty =
        DependencyProperty.Register(nameof(IsCharging), typeof(bool), typeof(BatteryRingControl),
            new PropertyMetadata(false, OnVisualPropertyChanged));

    public string Label
    {
        get => (string)GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    public int? Percent
    {
        get => (int?)GetValue(PercentProperty);
        set => SetValue(PercentProperty, value);
    }

    public bool IsCharging
    {
        get => (bool)GetValue(IsChargingProperty);
        set => SetValue(IsChargingProperty, value);
    }

    public BatteryRingControl()
    {
        InitializeComponent();
        Loaded += (_, _) => UpdateVisuals();
    }

    private static void OnVisualPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is BatteryRingControl ctrl)
            ctrl.UpdateVisuals();
    }

    private void UpdateVisuals()
    {
        LabelText.Text = Label;
        LabelText.Visibility = string.IsNullOrWhiteSpace(Label) ? Visibility.Collapsed : Visibility.Visible;
        ChargingBadge.Visibility = IsCharging ? Visibility.Visible : Visibility.Collapsed;

        if (Percent is null or < 0 or > 100)
        {
            PercentText.Text = "--";
            ArcPath.Data = null;
            return;
        }

        int pct = Percent.Value;
        PercentText.Text = $"{pct} %";

        string brushKey = pct < 15 ? "RedBrush" : pct < 25 ? "AmberBrush" : "GreenBrush";
        ArcPath.Stroke = TryFindResource(brushKey) as System.Windows.Media.Brush
                         ?? System.Windows.Media.Brushes.LimeGreen;

        // Кольцо 34px внутри контейнера 36x36: центр (18, 18), радиус 15.4
        const double cx = 18.0;
        const double cy = 18.0;
        const double r = 15.4;

        double angle = pct >= 100 ? 359.9 : pct / 100.0 * 360.0;
        if (angle <= 0.5)
        {
            ArcPath.Data = null;
            return;
        }

        double rad = (angle - 90.0) * Math.PI / 180.0;
        double endX = cx + r * Math.Cos(rad);
        double endY = cy + r * Math.Sin(rad);

        var figure = new PathFigure
        {
            StartPoint = new System.Windows.Point(cx, cy - r),
            IsClosed = false
        };
        figure.Segments.Add(new ArcSegment
        {
            Point = new System.Windows.Point(endX, endY),
            Size = new System.Windows.Size(r, r),
            IsLargeArc = angle > 180.0,
            SweepDirection = SweepDirection.Clockwise
        });

        ArcPath.Data = new PathGeometry([figure]);
    }
}
