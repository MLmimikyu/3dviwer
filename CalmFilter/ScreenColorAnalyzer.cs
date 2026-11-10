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

        const int sampleWidth = 96;
        int sampleHeight = Math.Clamp(sampleWidth * sourceHeight / sourceWidth, 54, 96);
        using var sample = new Bitmap(sampleWidth, sampleHeight, PixelFormat.Format24bppRgb);
        using (Graphics graphics = Graphics.FromImage(sample))
        {
            graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
            graphics.DrawImage(source, new Rectangle(0, 0, sample.Width, sample.Height));
        }

        var luminances = new List<double>(sample.Width * sample.Height / 2);
        var colorPixels = new List<Color>();
        var colorBuckets = new Dictionary<int, (int Count, long Red, long Green, long Blue)>();
        int shadowCount = 0;
        int highlightCount = 0;
        int totalCount = 0;

        // 테두리와 타이틀바 영향을 줄이기 위해 화면 안쪽 90%를 분석한다.
        int marginX = sample.Width / 20;
        int marginY = sample.Height / 20;
        for (int y = marginY; y < sample.Height - marginY; y++)
        for (int x = marginX; x < sample.Width - marginX; x++)
        {
            Color color = sample.GetPixel(x, y);
            double luminance = color.R * 0.2126 + color.G * 0.7152 + color.B * 0.0722;
            luminances.Add(luminance);
            totalCount++;
            if (luminance < 55) shadowCount++;
            if (luminance > 210) highlightCount++;

            int max = Math.Max(color.R, Math.Max(color.G, color.B));
            int min = Math.Min(color.R, Math.Min(color.G, color.B));
            int chroma = max - min;
            // 검은 여백, 회색 HUD, 흰 자막은 대표 색상 계산에서 제외한다.
            if (luminance is < 18 or > 238 || chroma < 12) continue;
            colorPixels.Add(color);
            int key = ((color.R >> 5) << 6) | ((color.G >> 5) << 3) | (color.B >> 5);
            colorBuckets.TryGetValue(key, out var bucket);
            colorBuckets[key] = (bucket.Count + 1, bucket.Red + color.R, bucket.Green + color.G, bucket.Blue + color.B);
        }

        if (totalCount == 0 || luminances.Count == 0) return Failed();
        luminances.Sort();
        int trim = luminances.Count / 20;
        double brightness = luminances.Skip(trim).Take(luminances.Count - trim * 2).Average();
        double red = colorPixels.Count > 0 ? colorPixels.Average(c => c.R) : brightness;
        double green = colorPixels.Count > 0 ? colorPixels.Average(c => c.G) : brightness;
        double blue = colorPixels.Count > 0 ? colorPixels.Average(c => c.B) : brightness;
        double saturation = colorPixels.Count == 0 ? 0 : colorPixels.Average(c =>
            (Math.Max(c.R, Math.Max(c.G, c.B)) - Math.Min(c.R, Math.Min(c.G, c.B))) /
            Math.Max(1, (int)Math.Max(c.R, Math.Max(c.G, c.B))));

        Color dominant = Color.FromArgb((int)red, (int)green, (int)blue);
        double confidence = 0;
        if (colorBuckets.Count > 0)
        {
            var strongest = colorBuckets.Values.MaxBy(bucket => bucket.Count);
            dominant = Color.FromArgb(
                (int)(strongest.Red / strongest.Count),
                (int)(strongest.Green / strongest.Count),
                (int)(strongest.Blue / strongest.Count));
            confidence = strongest.Count / (double)Math.Max(1, colorPixels.Count);
        }

        return new SceneColorInfo(
            brightness, red, green, blue,
            shadowCount / (double)totalCount,
            highlightCount / (double)totalCount,
            saturation, dominant, confidence, true);
    }

    private static SceneColorInfo Failed() => new(0, 0, 0, 0, 0, 0, 0, Color.Gray, 0, false);
}
