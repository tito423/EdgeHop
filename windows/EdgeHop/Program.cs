namespace EdgeHop;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        using var mutex = new Mutex(true, @"Local\EdgeHop.Singleton", out bool first);
        using var showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\EdgeHop.Show");
        if (!first)
        {
            showSignal.Set(); // ask the running instance to open its window
            return;
        }

        ApplicationConfiguration.Initialize();
        var app = new TrayApp(minimized: args.Contains("--minimized"));

        var sync = SynchronizationContext.Current!;
        new Thread(() =>
        {
            while (showSignal.WaitOne()) sync.Post(_ => app.ShowSettings(), null);
        }) { IsBackground = true }.Start();

        Application.Run(app);
    }
}
