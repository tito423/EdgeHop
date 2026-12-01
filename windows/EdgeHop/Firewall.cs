using System.Diagnostics;
using EdgeHop.Core;

namespace EdgeHop;

/// <summary>Windows Firewall rules so other devices on the LAN can reach EdgeHop.</summary>
internal static class Firewall
{
    private const string RuleName = "EdgeHop";

    public static bool RulesExist()
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo("netsh", $"advfirewall firewall show rule name=\"{RuleName}\" dir=in")
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true,
            })!;
            var output = p.StandardOutput.ReadToEnd();
            p.WaitForExit(5000);
            var exe = Environment.ProcessPath ?? "";
            return p.ExitCode == 0 && output.Contains(exe, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return true; // cannot tell: do not nag
        }
    }

    /// <summary>Adds the rules through one elevated netsh run (shows a UAC prompt). Returns false if declined.</summary>
    public static bool AddRules()
    {
        var exe = Environment.ProcessPath ?? "";
        var cmd =
            $"netsh advfirewall firewall delete rule name=\"{RuleName}\" & " +
            $"netsh advfirewall firewall add rule name=\"{RuleName}\" dir=in action=allow program=\"{exe}\" protocol=TCP localport={Node.TcpPort} profile=any enable=yes & " +
            $"netsh advfirewall firewall add rule name=\"{RuleName}\" dir=in action=allow program=\"{exe}\" protocol=UDP localport={Node.DiscoveryPort} profile=any enable=yes";
        try
        {
            using var p = Process.Start(new ProcessStartInfo("cmd.exe", "/c " + cmd)
            {
                UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden,
            })!;
            p.WaitForExit(15000);
            return RulesExist();
        }
        catch
        {
            return false; // UAC declined
        }
    }
}
