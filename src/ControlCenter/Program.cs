namespace ControlCenter;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        using var closeCommands = new CancellationTokenSource();
        using var form = new MainForm();
        form.Shown += (_, _) =>
        {
            var ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
            new CommandServer(form, ui).Start(closeCommands.Token);
        };
        try { Application.Run(form); }
        finally { closeCommands.Cancel(); }
    }
}
