using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace EarLink.App.Services;

/// <summary>
/// Нативная иконка в системном трее Windows с динамическим отображением заряда.
/// </summary>
public sealed class TrayIconManager : IDisposable
{
    private readonly NotifyIcon _notifyIcon;
    private Icon? _currentIcon;

    public event EventHandler? LeftClicked;
    public event EventHandler? OpenSettingsRequested;
    public event EventHandler? ShowCasePopupRequested;
    public event EventHandler? ToggleThemeRequested;
    public event EventHandler? ExitRequested;

    public TrayIconManager()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Открыть EarLink", null, (_, _) => OpenSettingsRequested?.Invoke(this, EventArgs.Empty));
        menu.Items.Add("Показать карточку кейса", null, (_, _) => ShowCasePopupRequested?.Invoke(this, EventArgs.Empty));
        menu.Items.Add("Сменить тему (Светлая / Тёмная)", null, (_, _) => ToggleThemeRequested?.Invoke(this, EventArgs.Empty));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Выход", null, (_, _) => ExitRequested?.Invoke(this, EventArgs.Empty));

        _notifyIcon = new NotifyIcon
        {
            Text = "EarLink",
            Visible = true,
            ContextMenuStrip = menu
        };

        _notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
                LeftClicked?.Invoke(this, EventArgs.Empty);
        };

        UpdateBattery(null, "EarLink — поиск наушников…");
    }

    public void UpdateBattery(int? minEarPercent, string tooltip)
    {
        _notifyIcon.Text = tooltip.Length > 63 ? tooltip[..63] : tooltip;

        var oldIcon = _currentIcon;
        _currentIcon = RenderTrayIcon(minEarPercent);
        _notifyIcon.Icon = _currentIcon;
        oldIcon?.Dispose();
    }

    private static Icon RenderTrayIcon(int? percent)
    {
        using var bmp = new Bitmap(32, 32);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.Clear(Color.Transparent);

        Color ringColor = percent switch
        {
            null => Color.FromArgb(180, 180, 190),
            < 15 => Color.FromArgb(255, 69, 58),
            < 25 => Color.FromArgb(255, 159, 10),
            _ => Color.FromArgb(48, 209, 88)
        };

        using var bgBrush = new SolidBrush(Color.FromArgb(230, 30, 31, 36));
        g.FillEllipse(bgBrush, 1, 1, 30, 30);

        using var trackPen = new Pen(Color.FromArgb(70, 255, 255, 255), 3f);
        g.DrawEllipse(trackPen, 3, 3, 26, 26);

        if (percent is >= 0 and <= 100)
        {
            using var arcPen = new Pen(ringColor, 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            float sweep = percent.Value >= 100 ? 360f : percent.Value / 100f * 360f;
            g.DrawArc(arcPen, 3, 3, 26, 26, -90f, sweep);

            string text = percent.Value >= 100 ? "99" : percent.Value.ToString();
            using var font = new Font("Segoe UI", 9.5f, FontStyle.Bold, GraphicsUnit.Pixel);
            using var textBrush = new SolidBrush(Color.White);
            var size = g.MeasureString(text, font);
            g.DrawString(text, font, textBrush, (32 - size.Width) / 2f + 0.5f, (32 - size.Height) / 2f + 0.5f);
        }
        else
        {
            using var dotBrush = new SolidBrush(Color.FromArgb(10, 132, 255));
            g.FillEllipse(dotBrush, 11, 11, 10, 10);
        }

        nint hIcon = bmp.GetHicon();
        try
        {
            return (Icon)Icon.FromHandle(hIcon).Clone();
        }
        finally
        {
            DestroyIcon(hIcon);
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool DestroyIcon(nint hIcon);

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _currentIcon?.Dispose();
    }
}
