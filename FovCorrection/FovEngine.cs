using System.Diagnostics;

namespace FovCorrection;

/// <summary>
/// Drives the vignette: reads motion, eases the restriction toward its target, and keeps the overlay
/// on top of the target window. Runs on the UI thread through a WinForms timer.
/// </summary>
internal sealed class FovEngine : IDisposable
{
    // Narrow quickly when motion starts and open slowly afterwards, which reads as calmer than the reverse.
    private const double AttackSeconds = 0.12;
    private const double ReleaseSeconds = 0.55;
    private const double MovementKeyWeight = 0.4;

    private readonly System.Windows.Forms.Timer timer = new() { Interval = 16 };
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly FovSettings settings;
    private MotionSensor? sensor;
    private VignetteOverlay? overlay;
    private IntPtr target;
    private double lastTick;

    public FovEngine(FovSettings settings)
    {
        this.settings = settings;
        timer.Tick += (_, _) => Tick();
    }

    public bool IsEnabled { get; private set; }

    /// <summary>Current share of the view covered, 0–1.</summary>
    public double Restriction { get; private set; }

    public double MouseSpeed => sensor?.MouseSpeed ?? 0;

    public string? LastError { get; private set; }

    public void SetTarget(IntPtr handle)
    {
        target = handle;
        if (IsEnabled && !NativeMethods.IsWindow(target)) SetEnabled(false);
    }

    public void SetEnabled(bool enabled)
    {
        if (enabled == IsEnabled) return;
        if (enabled)
        {
            if (target == IntPtr.Zero || !NativeMethods.IsWindow(target))
            {
                LastError = "대상 창을 찾을 수 없습니다.";
                return;
            }
            try
            {
                sensor = new MotionSensor();
            }
            catch (InvalidOperationException exception)
            {
                LastError = exception.Message;
                return;
            }
            LastError = null;
            overlay = new VignetteOverlay();
            lastTick = clock.Elapsed.TotalSeconds;
            IsEnabled = true;
            timer.Start();
        }
        else
        {
            IsEnabled = false;
            timer.Stop();
            sensor?.Dispose();
            sensor = null;
            overlay?.Close();
            overlay?.Dispose();
            overlay = null;
            Restriction = 0;
        }
    }

    private void Tick()
    {
        if (sensor is null || overlay is null) return;
        if (!NativeMethods.IsWindow(target))
        {
            SetEnabled(false);
            return;
        }

        double now = clock.Elapsed.TotalSeconds;
        double elapsed = Math.Clamp(now - lastTick, 0.001, 0.1);
        lastTick = now;
        sensor.Sample();

        bool targetActive = IsTargetActive();
        double motion = 0;
        if (targetActive)
        {
            motion = Math.Clamp(sensor.MouseSpeed / Math.Max(1, settings.FullEffectSpeed), 0, 1);
            if (settings.ReactToMovementKeys && MotionSensor.IsMovementKeyDown())
                motion = Math.Min(1, motion + MovementKeyWeight);
        }
        double baseLevel = settings.BaseRestrictionPercent / 100.0;
        double maxLevel = Math.Max(baseLevel, settings.MaxRestrictionPercent / 100.0);
        double goal = baseLevel + (maxLevel - baseLevel) * EaseInOut(motion);
        double tau = goal > Restriction ? AttackSeconds : ReleaseSeconds;
        Restriction += (goal - Restriction) * (1 - Math.Exp(-elapsed / tau));

        bool show = targetActive && !NativeMethods.IsIconic(target) && Restriction > 0.004;
        if (!show)
        {
            overlay.Conceal();
            return;
        }
        if (!NativeMethods.GetWindowRect(target, out var rect)) return;
        var bounds = Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom);
        // Paint first, then show: a layered window shown before its first UpdateLayeredWindow stays empty.
        overlay.Render(bounds, Restriction);
        if (!overlay.Visible) overlay.Show();
        LastError = overlay.LastUpdateFailed ? "오버레이를 그리지 못했습니다." : null;
    }

    /// <summary>The vignette shows only while the target (or this app, for previewing settings) is in front.</summary>
    private bool IsTargetActive()
    {
        IntPtr foreground = NativeMethods.GetForegroundWindow();
        if (foreground == target) return true;
        NativeMethods.GetWindowThreadProcessId(foreground, out uint processId);
        return processId == (uint)Environment.ProcessId;
    }

    private static double EaseInOut(double x) => x * x * (3 - 2 * x);

    public void Dispose()
    {
        SetEnabled(false);
        timer.Dispose();
    }
}
