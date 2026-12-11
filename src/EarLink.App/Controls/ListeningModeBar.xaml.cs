using System.Windows;
using EarLink.Core.Models;

namespace EarLink.App.Controls;

public partial class ListeningModeBar : System.Windows.Controls.UserControl
{
    public static readonly DependencyProperty ModeGroupNameProperty =
        DependencyProperty.Register(nameof(ModeGroupName), typeof(string), typeof(ListeningModeBar),
            new PropertyMetadata("ListeningModeGroup"));

    public string ModeGroupName
    {
        get => (string)GetValue(ModeGroupNameProperty);
        set => SetValue(ModeGroupNameProperty, value);
    }

    public event EventHandler<NoiseControlMode>? ModeSelected;

    public ListeningModeBar()
    {
        InitializeComponent();
    }

    private void Transparency_Click(object sender, RoutedEventArgs e)
    {
        UpdateLabelHighlight(NoiseControlMode.Transparency);
        ModeSelected?.Invoke(this, NoiseControlMode.Transparency);
    }

    private void Adaptive_Click(object sender, RoutedEventArgs e)
    {
        UpdateLabelHighlight(NoiseControlMode.Adaptive);
        ModeSelected?.Invoke(this, NoiseControlMode.Adaptive);
    }

    private void Anc_Click(object sender, RoutedEventArgs e)
    {
        UpdateLabelHighlight(NoiseControlMode.NoiseCancellation);
        ModeSelected?.Invoke(this, NoiseControlMode.NoiseCancellation);
    }

    private void UpdateLabelHighlight(NoiseControlMode active)
    {
        var primary = TryFindResource("TextPrimaryBrush") as System.Windows.Media.Brush;
        var secondary = TryFindResource("TextSecondaryBrush") as System.Windows.Media.Brush;

        LblTransparency.Foreground = active == NoiseControlMode.Transparency ? primary : secondary;
        LblAdaptive.Foreground = active == NoiseControlMode.Adaptive ? primary : secondary;
        LblAnc.Foreground = active == NoiseControlMode.NoiseCancellation ? primary : secondary;
    }
}
