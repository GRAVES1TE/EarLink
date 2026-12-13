using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using EarLink.App.Controls;

namespace EarLink.Tests;

public sealed class HeadphonesIllustrationTests
{
    [Fact]
    public void RendersSymmetricArtworkAndUpdatesLedColor()
    {
        RunInSta(() =>
        {
            const int width = 640;
            const int height = 472;

            var control = new HeadphonesIllustration
            {
                Width = 320,
                Height = 236,
                LedIsAmber = false
            };

            byte[] greenPixels = RenderControlPixels(control, width, height);

            // Проверяем, что иллюстрация не пустая (непрозрачные пиксели по центру корпуса)
            int opaqueCount = 0;
            for (int i = 3; i < greenPixels.Length; i += 4)
            {
                if (greenPixels[i] > 200)
                    opaqueCount++;
            }
            Assert.True(opaqueCount > 40_000, $"Expected > 40000 opaque pixels, got {opaqueCount}");

            // Проверяем симметрию левой и правой половин (вокруг X = 320)
            long totalDiff = 0;
            int compared = 0;
            for (int y = 40; y < 440; y += 2)
            {
                for (int x = 80; x < 310; x += 2)
                {
                    int leftIdx = (y * width + x) * 4;
                    int rightIdx = (y * width + (width - 1 - x)) * 4;
                    totalDiff += Math.Abs(greenPixels[leftIdx + 0] - greenPixels[rightIdx + 0]);
                    totalDiff += Math.Abs(greenPixels[leftIdx + 1] - greenPixels[rightIdx + 1]);
                    totalDiff += Math.Abs(greenPixels[leftIdx + 2] - greenPixels[rightIdx + 2]);
                    compared += 3;
                }
            }
            double meanSymmetryDiff = totalDiff / (double)compared;
            Assert.True(meanSymmetryDiff < 3.5, $"Expected symmetric left/right rendering, mean diff={meanSymmetryDiff:F2}");

            // Центр светодиода в Canvas (160, 131) -> в 640x472 это (320, 262)
            var (gB, gG, gR, _) = GetPixel(greenPixels, width, 320, 262);
            Assert.True(gG > gR && gG > gB, $"Expected green LED pixel at center, got R={gR}, G={gG}, B={gB}");

            control.LedIsAmber = true;
            byte[] amberPixels = RenderControlPixels(control, width, height);
            var (aB, aG, aR, _) = GetPixel(amberPixels, width, 320, 262);
            Assert.True(aR > aG && aG > aB, $"Expected amber LED pixel at center, got R={aR}, G={aG}, B={aB}");
        });
    }

    private static byte[] RenderControlPixels(FrameworkElement element, int pixelWidth, int pixelHeight)
    {
        element.Measure(new Size(element.Width, element.Height));
        element.Arrange(new Rect(0, 0, element.Width, element.Height));
        element.UpdateLayout();

        double dpiX = 96.0 * (pixelWidth / element.Width);
        double dpiY = 96.0 * (pixelHeight / element.Height);
        var rtb = new RenderTargetBitmap(pixelWidth, pixelHeight, dpiX, dpiY, PixelFormats.Pbgra32);
        rtb.Render(element);

        byte[] buffer = new byte[pixelWidth * pixelHeight * 4];
        rtb.CopyPixels(buffer, pixelWidth * 4, 0);
        return buffer;
    }

    private static (byte b, byte g, byte r, byte a) GetPixel(byte[] pixels, int strideWidth, int x, int y)
    {
        int idx = (y * strideWidth + x) * 4;
        return (pixels[idx + 0], pixels[idx + 1], pixels[idx + 2], pixels[idx + 3]);
    }

    private static void RunInSta(Action action)
    {
        Exception? captured = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                captured = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (captured is not null)
            throw new AggregateException(captured);
    }
}
