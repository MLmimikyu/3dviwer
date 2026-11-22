namespace CalmFilter;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        var view = new MainForm { Dock = DockStyle.Fill };
        var window = new Form { Text = "Calm Filter - 화면 인식 색상 보정", ClientSize = new Size(690, 470), MinimumSize = new Size(620, 490), StartPosition = FormStartPosition.CenterScreen };
        window.Controls.Add(view);
        Application.Run(window);
    }
}
