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

    /// <summary>
    /// Enabled third-party firewalls registered with Windows Security Center (Avast, McAfee,
    /// Kaspersky …). Those filter traffic themselves and ignore Windows Firewall rules, so the
    /// phone can be blocked even though the EdgeHop rule exists.
    /// </summary>
    public static List<string> ThirdPartyFirewalls()
    {
        var list = new List<string>();
        try
        {
            using var p = Process.Start(new ProcessStartInfo("powershell.exe",
                "-NoProfile -NonInteractive -Command \"Get-CimInstance -Namespace root/SecurityCenter2 -ClassName FirewallProduct | ForEach-Object { $_.displayName + '|' + $_.productState }\"")
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true,
                StandardOutputEncoding = System.Text.Encoding.UTF8,
            })!;
            var output = p.StandardOutput.ReadToEnd();
            p.WaitForExit(10000);
            foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var parts = line.Split('|');
                if (parts.Length != 2 || !int.TryParse(parts[1], out var state)) continue;
                // productState byte 1: 0x10/0x11 = enabled, 0x00/0x01 = disabled
                bool on = ((state >> 8) & 0xF0) == 0x10;
                if (on && !parts[0].Contains("Windows", StringComparison.OrdinalIgnoreCase)) list.Add(parts[0]);
            }
        }
        catch { }
        return list.Distinct().ToList();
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
