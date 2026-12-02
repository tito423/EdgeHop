using System.Diagnostics;
using System.Security.Principal;
using EdgeHop.Core;

namespace EdgeHop;

/// <summary>Windows Firewall rules so other devices on the LAN can reach EdgeHop.</summary>
internal static class Firewall
{
    private const string RuleName = "EdgeHop";

    public static bool IsElevated
    {
        get
        {
            using var id = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
        }
    }

    public static bool RulesExist()
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo("netsh", $"advfirewall firewall show rule name=\"{RuleName}\" dir=in verbose") // only verbose prints Program:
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

    /// <summary>
    /// Replaces the rules with ones for this exe. Runs netsh directly when elevated (the normal case:
    /// the app manifest requires admin); otherwise through one UAC prompt. Returns false on failure.
    /// </summary>
    public static bool AddRules()
    {
        var exe = Environment.ProcessPath ?? "";
        RunNetsh($"advfirewall firewall delete rule name=\"{RuleName}\"",
                 $"advfirewall firewall add rule name=\"{RuleName}\" dir=in action=allow program=\"{exe}\" protocol=TCP localport={Node.TcpPort} profile=any enable=yes",
                 $"advfirewall firewall add rule name=\"{RuleName}\" dir=in action=allow program=\"{exe}\" protocol=UDP localport={Node.DiscoveryPort} profile=any enable=yes");
        return RulesExist();
    }

    /// <summary>Deletes every rule named EdgeHop (any direction, any program).</summary>
    public static void RemoveRules() => RunNetsh($"advfirewall firewall delete rule name=\"{RuleName}\"");

    private static void RunNetsh(params string[] commands)
    {
        try
        {
            if (IsElevated)
            {
                foreach (var args in commands)
                {
                    using var p = Process.Start(new ProcessStartInfo("netsh", args)
                    {
                        UseShellExecute = false, CreateNoWindow = true,
                        RedirectStandardOutput = true, RedirectStandardError = true,
                    })!;
                    p.StandardOutput.ReadToEnd();
                    p.StandardError.ReadToEnd();
                    p.WaitForExit(15000);
                }
            }
            else
            {
                var cmd = string.Join(" & ", commands.Select(c => "netsh " + c));
                using var p = Process.Start(new ProcessStartInfo("cmd.exe", "/c " + cmd)
                {
                    UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden,
                })!;
                p.WaitForExit(15000);
            }
        }
        catch
        {
            // UAC declined or netsh missing: callers re-check RulesExist()
        }
    }
}
