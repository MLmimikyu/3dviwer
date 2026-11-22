namespace ControlCenter;

public sealed partial class MainForm
{
    private readonly DeveloperTelemetry developerTelemetry = new();
    private readonly System.Windows.Forms.Timer developerTimer = new() { Interval = 250 };
    private DeveloperGraphForm? developerGraph;

    private void InitializeDeveloperTools()
    {
        KeyPreview = true;
        KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Oemtilde && e.KeyValue != 192) return;
            e.Handled = true;
            e.SuppressKeyPress = true;
            ToggleDeveloperGraph();
        };
        developerTimer.Tick += (_, _) => developerTelemetry.Capture(
            calm.IsFilterEnabled,
            mouse.IsActive,
            calm.CorrectionStatus);
        developerTimer.Start();
        FormClosed += (_, _) =>
        {
            developerTimer.Dispose();
            developerGraph?.Close();
            developerGraph?.Dispose();
        };
    }

    private void ToggleDeveloperGraph()
    {
        if (developerGraph is { IsDisposed: false, Visible: true })
        {
            developerGraph.Hide();
            return;
        }

        if (developerGraph is null || developerGraph.IsDisposed)
            developerGraph = new DeveloperGraphForm(developerTelemetry);

        developerTelemetry.AddEvent("개발자 그래프 열림");
        developerGraph.StartPosition = FormStartPosition.Manual;
        Rectangle area = Screen.FromControl(this).WorkingArea;
        developerGraph.Location = new Point(
            Math.Max(area.Left, Left - developerGraph.Width - 12),
            Math.Max(area.Top, Top));
        developerGraph.Show(this);
        developerGraph.BringToFront();
    }
}
