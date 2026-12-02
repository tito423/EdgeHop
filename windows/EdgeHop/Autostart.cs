using System.Diagnostics;
using System.Security;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32;

namespace EdgeHop;

/// <summary>
/// Starts EdgeHop at logon through a Task Scheduler task. EdgeHop requires administrator rights,
/// and Windows silently skips elevated apps listed under the Run key; a task with
/// RunLevel=HighestAvailable starts it elevated with no UAC prompt.
/// </summary>
internal static class Autostart
{
    private const string TaskName = "EdgeHop";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static bool IsEnabled() => Schtasks($"/query /tn \"{TaskName}\"") == 0;

    /// <summary>Creates (or replaces) the logon task for the current user. Needs elevation.</summary>
    public static bool Enable()
    {
        RemoveLegacyRunValue();
        var exe = Environment.ProcessPath ?? "";
        var user = WindowsIdentity.GetCurrent().Name;
        var xml = $"""
            <?xml version="1.0" encoding="UTF-16"?>
            <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
              <RegistrationInfo>
                <Author>EdgeHop</Author>
                <Description>Starts EdgeHop (one mouse and keyboard across devices) at logon.</Description>
              </RegistrationInfo>
              <Triggers>
                <LogonTrigger>
                  <Enabled>true</Enabled>
                  <UserId>{Esc(user)}</UserId>
                </LogonTrigger>
              </Triggers>
              <Principals>
                <Principal id="Author">
                  <UserId>{Esc(user)}</UserId>
                  <LogonType>InteractiveToken</LogonType>
                  <RunLevel>HighestAvailable</RunLevel>
                </Principal>
              </Principals>
              <Settings>
                <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
                <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                <AllowHardTerminate>true</AllowHardTerminate>
                <StartWhenAvailable>false</StartWhenAvailable>
                <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>
                <IdleSettings>
                  <StopOnIdleEnd>false</StopOnIdleEnd>
                  <RestartOnIdle>false</RestartOnIdle>
                </IdleSettings>
                <AllowStartOnDemand>true</AllowStartOnDemand>
                <Enabled>true</Enabled>
                <Hidden>false</Hidden>
                <RunOnlyIfIdle>false</RunOnlyIfIdle>
                <WakeToRun>false</WakeToRun>
                <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
                <Priority>4</Priority>
              </Settings>
              <Actions Context="Author">
                <Exec>
                  <Command>{Esc(exe)}</Command>
                  <Arguments>--minimized</Arguments>
                  <WorkingDirectory>{Esc(Path.GetDirectoryName(exe) ?? "")}</WorkingDirectory>
                </Exec>
              </Actions>
            </Task>
            """;

        var file = Path.Combine(Path.GetTempPath(), $"EdgeHop-task-{Environment.ProcessId}.xml");
        try
        {
            File.WriteAllText(file, xml, Encoding.Unicode); // schtasks /xml wants UTF-16
            return Schtasks($"/create /tn \"{TaskName}\" /xml \"{file}\" /f") == 0;
        }
        catch
        {
            return false;
        }
        finally
        {
            try { File.Delete(file); } catch { }
        }
    }

    public static bool Disable()
    {
        RemoveLegacyRunValue();
        return !IsEnabled() || Schtasks($"/delete /tn \"{TaskName}\" /f") == 0;
    }

    /// <summary>v1.0 used an HKCU Run value; an elevated app cannot start from there, so move it to the task.</summary>
    public static void MigrateLegacyRunValue()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(RunKey);
            if (k?.GetValue(TaskName) == null) return;
        }
        catch { return; }
        if (!IsEnabled()) Enable();
        RemoveLegacyRunValue();
    }

    private static void RemoveLegacyRunValue()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
            k?.DeleteValue(TaskName, false);
        }
        catch { /* nothing to clean */ }
    }

    private static string Esc(string s) => SecurityElement.Escape(s) ?? "";

    private static int Schtasks(string args)
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo("schtasks.exe", args)
            {
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true,
            })!;
            p.StandardOutput.ReadToEnd();
            p.StandardError.ReadToEnd();
            if (!p.WaitForExit(15000)) { try { p.Kill(); } catch { } return -1; }
            return p.ExitCode;
        }
        catch
        {
            return -1;
        }
    }
}
