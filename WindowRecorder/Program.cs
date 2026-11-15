namespace WindowRecorder;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        var view = new MainForm { Dock = DockStyle.Fill };
        var window = new Form { Text = "창 녹화기", ClientSize = new Size(670, 245), MinimumSize = new Size(600, 280), StartPosition = FormStartPosition.CenterScreen };
        window.Controls.Add(view);
        window.FormClosing += (_, e) => { if (!view.ConfirmShutdown()) e.Cancel = true; };
        Application.Run(window);
    }
}
