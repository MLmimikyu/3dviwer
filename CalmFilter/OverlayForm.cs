using System.Drawing.Drawing2D;

namespace CalmFilter;

internal sealed class OverlayForm : Form
{
    private readonly IntPtr targetWindow;
    private readonly System.Windows.Forms.Timer followTimer = new() { Interval = 50 };
    private double currentOpacity = 0.02;
    private Color currentColor = Color.FromArgb(244, 224, 190);

    public bool ShowReferencePoint { get; set; } = true;
    public int ReferenceSize { get; set; } = 10;
    public Color ReferenceColor { get; set; } = Color.White;

    public OverlayForm(IntPtr targetWindow)
    {
        this.targetWindow = targetWindow;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = currentColor;
        Opacity = currentOpacity;
        DoubleBuffered = true;
        followTimer.Tick += (_, _) => FollowTarget();
        followTimer.Start();
    }

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams parameters = base.CreateParams;
            parameters.ExStyle |= (int)(NativeMethods.WsExTransparent | NativeMethods.WsExLayered |
                                        NativeMethods.WsExNoActivate | NativeMethods.WsExToolWindow);
            return parameters;
        }
    }

    protected override bool ShowWithoutActivation => true;

    public void SetFilter(Color color, double opacity)
    {
        double targetOpacity = Math.Clamp(opacity, 0.02, 0.28);
        currentOpacity += (targetOpacity - currentOpacity) * 0.16;
        currentColor = Blend(currentColor, color, 0.12);
        if (Math.Abs(Opacity - currentOpacity) >= 0.004) Opacity = currentOpacity;
        if (ColorDistance(BackColor, currentColor) >= 4) BackColor = currentColor;
        Invalidate();
    }

    private void FollowTarget()
    {
        if (!NativeMethods.IsWindow(targetWindow))
        {
            Close();
            return;
        }
        Visible = !NativeMethods.IsIconic(targetWindow);
        if (!Visible || !NativeMethods.GetWindowRect(targetWindow, out var rect)) return;
        var next = Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom);
        if (Bounds != next) Bounds = next;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (!ShowReferencePoint) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        float centerX = ClientSize.Width / 2f;
        float centerY = ClientSize.Height / 2f;
        using var shadow = new Pen(Color.Black, 5);
        using var pen = new Pen(ReferenceColor, 3);
        e.Graphics.DrawEllipse(shadow, centerX - ReferenceSize, centerY - ReferenceSize, ReferenceSize * 2, ReferenceSize * 2);
        e.Graphics.DrawEllipse(pen, centerX - ReferenceSize, centerY - ReferenceSize, ReferenceSize * 2, ReferenceSize * 2);
    }

    private static Color Blend(Color from, Color to, double amount) => Color.FromArgb(
        (int)(from.R + (to.R - from.R) * amount),
        (int)(from.G + (to.G - from.G) * amount),
        (int)(from.B + (to.B - from.B) * amount));

    private static int ColorDistance(Color first, Color second) =>
        Math.Abs(first.R - second.R) + Math.Abs(first.G - second.G) + Math.Abs(first.B - second.B);

    protected override void Dispose(bool disposing)
    {
        if (disposing) followTimer.Dispose();
        base.Dispose(disposing);
    }
}
