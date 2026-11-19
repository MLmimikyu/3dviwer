using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace FovCorrection;

/// <summary>
/// Click-through window over the target that darkens the edges of the view with a soft elliptical
/// vignette. It uses per-pixel alpha (UpdateLayeredWindow), so the center stays fully clear.
/// </summary>
internal sealed class VignetteOverlay : Form
{
    private const float Feather = 0.38f;
    private const byte EdgeAlpha = 240;

    private Bitmap? canvas;
    private Rectangle lastBounds;
    private double lastRestriction = -1;

    public VignetteOverlay()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
    }

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams parameters = base.CreateParams;
            parameters.ExStyle |= NativeMethods.WsExLayered | NativeMethods.WsExTransparent | NativeMethods.WsExNoActivate |
                                  NativeMethods.WsExToolWindow | NativeMethods.WsExTopmost;
            return parameters;
        }
    }

    protected override bool ShowWithoutActivation => true;

    /// <summary>Hides the overlay and forgets the last frame, so the next <see cref="Render"/> repaints it.</summary>
    public void Conceal()
    {
        lastRestriction = -1;
        if (Visible) Hide();
    }

    /// <summary>Redraws the vignette over <paramref name="bounds"/>; restriction 0 is clear, 1 is fully closed.</summary>
    public void Render(Rectangle bounds, double restriction)
    {
        if (bounds.Width < 8 || bounds.Height < 8) return;
        if (bounds == lastBounds && Math.Abs(restriction - lastRestriction) < 0.003) return;
        lastBounds = bounds;
        lastRestriction = restriction;

        if (canvas is null || canvas.Size != bounds.Size)
        {
            canvas?.Dispose();
            canvas = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppArgb);
        }

        using (var g = Graphics.FromImage(canvas))
        {
            g.CompositingMode = CompositingMode.SourceCopy;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.FromArgb(EdgeAlpha, 0, 0, 0));
            // At restriction 0 the clear core of the ellipse reaches the window corners, so nothing is darkened.
            double scale = Math.Sqrt(2) / (1 - Feather) * (1 - Math.Clamp(restriction, 0, 0.95));
            float rx = (float)(bounds.Width / 2.0 * scale);
            float ry = (float)(bounds.Height / 2.0 * scale);
            float cx = bounds.Width / 2f;
            float cy = bounds.Height / 2f;
            using var path = new GraphicsPath();
            path.AddEllipse(cx - rx, cy - ry, rx * 2, ry * 2);
            using var brush = new PathGradientBrush(path)
            {
                CenterPoint = new PointF(cx, cy),
                InterpolationColors = new ColorBlend
                {
                    Colors = [Color.FromArgb(EdgeAlpha, 0, 0, 0), Color.FromArgb(EdgeAlpha / 2, 0, 0, 0), Color.FromArgb(0, 0, 0, 0), Color.FromArgb(0, 0, 0, 0)],
                    Positions = [0f, Feather * 0.45f, Feather, 1f]
                }
            };
            g.FillPath(brush, path);
        }
        Push(bounds.Location);
    }

    private void Push(Point location)
    {
        if (canvas is null) return;
        IntPtr screenDc = NativeMethods.GetDC(IntPtr.Zero);
        IntPtr memoryDc = NativeMethods.CreateCompatibleDC(screenDc);
        IntPtr bitmap = CreatePremultipliedDib(canvas, screenDc);
        IntPtr previous = NativeMethods.SelectObject(memoryDc, bitmap);
        try
        {
            var size = new NativeMethods.NativeSize { Width = canvas.Width, Height = canvas.Height };
            var source = new NativeMethods.NativePoint();
            var destination = new NativeMethods.NativePoint { X = location.X, Y = location.Y };
            var blend = new NativeMethods.BlendFunction
            {
                BlendOp = NativeMethods.AcSrcOver,
                SourceConstantAlpha = 255,
                AlphaFormat = NativeMethods.AcSrcAlpha
            };
            LastUpdateFailed = !NativeMethods.UpdateLayeredWindow(Handle, screenDc, ref destination, ref size, memoryDc, ref source, 0, ref blend, NativeMethods.UlwAlpha);
        }
        finally
        {
            NativeMethods.SelectObject(memoryDc, previous);
            NativeMethods.DeleteObject(bitmap);
            NativeMethods.DeleteDC(memoryDc);
            NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    public bool LastUpdateFailed { get; private set; }

    /// <summary>
    /// Copies the canvas into a top-down 32-bit DIB with premultiplied alpha, the format
    /// UpdateLayeredWindow expects. Bitmap.GetHbitmap does not keep per-pixel alpha reliably.
    /// </summary>
    private static IntPtr CreatePremultipliedDib(Bitmap source, IntPtr screenDc)
    {
        var info = new NativeMethods.BitmapInfoHeader
        {
            Size = System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.BitmapInfoHeader>(),
            Width = source.Width,
            Height = -source.Height,
            Planes = 1,
            BitCount = 32
        };
        IntPtr dib = NativeMethods.CreateDIBSection(screenDc, ref info, 0, out IntPtr bits, IntPtr.Zero, 0);
        if (dib == IntPtr.Zero) throw new InvalidOperationException("오버레이 비트맵을 만들지 못했습니다.");
        var rect = new Rectangle(Point.Empty, source.Size);
        BitmapData data = source.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
        try
        {
            int rowBytes = source.Width * 4;
            var row = new byte[rowBytes];
            for (int y = 0; y < source.Height; y++)
            {
                System.Runtime.InteropServices.Marshal.Copy(data.Scan0 + y * data.Stride, row, 0, rowBytes);
                System.Runtime.InteropServices.Marshal.Copy(row, 0, bits + y * rowBytes, rowBytes);
            }
        }
        finally
        {
            source.UnlockBits(data);
        }
        return dib;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) canvas?.Dispose();
        base.Dispose(disposing);
    }
}
