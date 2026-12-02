using System.Diagnostics;

namespace EdgeHop;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        // Installer hooks: no UI, no single-instance check.
        //   --register [--no-autostart]  firewall rules + logon task (or remove the task)
        //   --unregister                 stop running copies, remove the task and the firewall rules
        if (args.Contains("--register")) return Register(autostart: !args.Contains("--no-autostart"));
        if (args.Contains("--unregister")) return Unregister();

        bool snapshot = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("EDGEHOP_SNAPSHOT"));
        using var mutex = new Mutex(true, snapshot ? @"Local\EdgeHop.Snapshot" : @"Local\EdgeHop.Singleton", out bool first);
        using var showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\EdgeHop.Show");
        if (!first)
        {
            showSignal.Set(); // ask the running instance to open its window
            return 0;
        }

        Autostart.MigrateLegacyRunValue();

        ApplicationConfiguration.Initialize();
        var app = new TrayApp(minimized: args.Contains("--minimized"));

        var sync = SynchronizationContext.Current!;
        new Thread(() =>
        {
            while (showSignal.WaitOne()) sync.Post(_ => app.ShowSettings(), null);
        }) { IsBackground = true }.Start();

        Application.Run(app);
        return 0;
    }

    private static int Register(bool autostart)
    {
        bool fw = Firewall.AddRules();
        bool task = autostart ? Autostart.Enable() : Autostart.Disable();
        return fw && task ? 0 : 1;
    }

    private static int Unregister()
    {
        var self = Environment.ProcessId;
        foreach (var p in Process.GetProcessesByName("EdgeHop"))
        {
            using (p)
            {
                if (p.Id == self) continue;
                try { p.Kill(); p.WaitForExit(5000); } catch { /* already gone or not ours */ }
            }
        }
        Autostart.Disable();
        Firewall.RemoveRules();
        return 0;
    }
}
