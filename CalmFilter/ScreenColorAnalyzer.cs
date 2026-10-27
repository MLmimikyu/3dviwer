using System.Drawing.Imaging;

namespace CalmFilter;

internal static class ScreenColorAnalyzer
{
    private const uint PrintWindowFullContent = 2;

    public static SceneColorInfo Analyze(IntPtr window)
    {
        if (!NativeMethods.GetWindowRect(window, out var rect)) return Failed();
        int sourceWidth = rect.Right - rect.Left;
        int sourceHeight = rect.Bottom - rect.Top;
        if (sourceWidth < 20 || sourceHeight < 20) return Failed();

        using var source = new Bitmap(sourceWidth, sourceHeight, PixelFormat.Format32bppArgb);
        using (Graphics graphics = Graphics.FromImage(source))
        {
            IntPtr dc = graphics.GetHdc();
            bool captured;
            try { captured = NativeMethods.PrintWindow(window, dc, PrintWindowFullContent); }
            finally { graphics.ReleaseHdc(dc); }
            if (!captured) return Failed();
        }

        const int sampleWidth = 64;
        int sampleHeight = Math.Max(36, sampleWidth * sourceHeight / sourceWidth);
        using var sample = new Bitmap(sampleWidth, sampleHeight, PixelFormat.Format24bppRgb);
        using (Graphics graphics = Graphics.FromImage(sample))
            graphics.DrawImage(source, new Rectangle(0, 0, sample.Width, sample.Height));

        double red = 0, green = 0, blue = 0;
        int count = 0;
        for (int y = 2; y < sample.Height - 2; y += 2)
        for (int x = 2; x < sample.Width - 2; x += 2)
        {
            Color color = sample.GetPixel(x, y);
            red += color.R;
            green += color.G;
            blue += color.B;
            count++;
        }
        if (count == 0) return Failed();
        red /= count;
        green /= count;
        blue /= count;
        double brightness = red * 0.2126 + green * 0.7152 + blue * 0.0722;
        return new SceneColorInfo(brightness, red, green, blue, true);
    }

    private static SceneColorInfo Failed() => new(0, 0, 0, 0, false);
}
