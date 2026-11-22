namespace MouseSmootherWindows;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        var view = new MainForm { Dock = DockStyle.Fill };
        var window = new Form { Text = "Mouse Motion Rate Limiter for Windows", ClientSize = new Size(520, 330), MinimumSize = new Size(500, 360), StartPosition = FormStartPosition.CenterScreen };
        window.Controls.Add(view);
        Application.Run(window);
    }
}
