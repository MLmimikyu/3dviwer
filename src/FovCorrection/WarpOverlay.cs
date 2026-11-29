namespace FovCorrection;

internal sealed class WarpOverlay : Form
{
    private const int WsExNoRedirectionBitmap = 0x00200000;
    private const int WmNcHitTest = 0x0084;
    private const int HtTransparent = -1;
    private Bitmap? frame;
    private readonly bool useComposition;

    public WarpOverlay(bool useComposition = false)
    {
        this.useComposition = useComposition;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        DoubleBuffered = true;
        if (!useComposition) Opacity = 0.999;
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var parameters = base.CreateParams;
            parameters.ExStyle |= NativeMethods.WsExTransparent | NativeMethods.WsExNoActivate | NativeMethods.WsExToolWindow;
            // A top-level transparent window needs layering for input to reach other processes.
            if (useComposition) parameters.ExStyle |= NativeMethods.WsExLayered | WsExNoRedirectionBitmap;
            return parameters;
        }
    }

    protected override bool ShowWithoutActivation => true;

    public void Present(Bitmap bitmap, Rectangle bounds, IntPtr target)
    {
        frame?.Dispose();
        frame = bitmap;
        ShowOver(bounds, target);
        Invalidate();
    }

    public void ShowOver(Rectangle bounds, IntPtr target)
    {
        Bounds = bounds;
        bool targetTopmost = IsTopmost(target);
        if (TopMost != targetTopmost) TopMost = targetTopmost;
        if (!Visible) Show();
        // Place the image immediately above the target, preserving windows already in front.
        IntPtr aboveTarget = NativeMethods.GetWindow(target, NativeMethods.GwHwndPrev);
        if (aboveTarget != Handle)
        {
            IntPtr insertAfter = aboveTarget;
            if (!targetTopmost && IsTopmost(aboveTarget))
                insertAfter = IntPtr.Zero;
            else if (targetTopmost && aboveTarget == IntPtr.Zero)
                insertAfter = new IntPtr(-1);
            NativeMethods.SetWindowPos(Handle, insertAfter, 0, 0, 0, 0, NativeMethods.SwpKeepBoundsWithoutActivation);
        }
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == WmNcHitTest)
        {
            message.Result = new IntPtr(HtTransparent);
            return;
        }
        base.WndProc(ref message);
    }

    private static bool IsTopmost(IntPtr window) =>
        window != IntPtr.Zero && (NativeMethods.GetWindowLong(window, NativeMethods.GwlExStyle) & NativeMethods.WsExTopmost) != 0;

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        if (frame is null && !useComposition) base.OnPaintBackground(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (frame is null) return;
        if (frame.Size == ClientSize)
            e.Graphics.DrawImageUnscaled(frame, Point.Empty);
        else
            e.Graphics.DrawImage(frame, ClientRectangle);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) frame?.Dispose();
        base.Dispose(disposing);
    }
}
