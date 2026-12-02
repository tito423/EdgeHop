using System.Text.Json;
using System.Text.Json.Serialization;
using EdgeHop.Core;

namespace EdgeHop;

internal sealed class AppSettings
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..16];
    public string Name { get; set; } = Environment.MachineName;
    public string Code { get; set; } = KeyDerivation.NewCode();

    /// <summary>Which device sits on which edge of this computer's screen.</summary>
    public Dictionary<Edge, string> Layout { get; set; } = new();

    /// <summary>Last known names, so the layout still shows offline devices.</summary>
    public Dictionary<string, string> KnownNames { get; set; } = new();
    public Dictionary<string, DeviceOs> KnownOs { get; set; } = new();

    /// <summary>Last IPv4 address of every paired device, dialled directly on start.</summary>
    public Dictionary<string, string> KnownAddresses { get; set; } = new();

    public List<string> ManualPeers { get; set; } = new();
    public bool BlockCorners { get; set; } = true;
    public bool EdgePush { get; set; } = true;
    public bool ClipboardSync { get; set; } = true;

    /// <summary>Crossing is suspended (tray / sidebar "pause").</summary>
    public bool Paused { get; set; }

    /// <summary>How long the pointer must rest against an edge before it crosses (ms).</summary>
    public int SwitchDelayMs { get; set; }

    /// <summary>Ctrl + Alt + arrow jumps straight to the device on that side.</summary>
    public bool HotkeySwitch { get; set; } = true;

    /// <summary>Pointer speed multiplier while another device controls this PC.</summary>
    public double TargetSpeed { get; set; } = 1.0;

    /// <summary>Tray notifications when a device connects or disconnects.</summary>
    public bool Notifications { get; set; } = true;

    /// <summary>Show a small bubble with the device name when the pointer crosses.</summary>
    public bool SwitchToast { get; set; } = true;

    /// <summary>Scan the LAN for devices while nothing is connected.</summary>
    public bool AutoScan { get; set; } = true;

    /// <summary>Index into the UI accent palette.</summary>
    public int Accent { get; set; }

    /// <summary>Backed by the "EdgeHop" Task Scheduler logon task (see <see cref="Autostart"/>).</summary>
    [JsonIgnore]
    public bool StartWithWindows
    {
        get => Autostart.IsEnabled();
        set { if (value) Autostart.Enable(); else Autostart.Disable(); }
    }

    private static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "EdgeHop");
    private static readonly string FilePath = Path.Combine(Dir, "settings.json");
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    [JsonIgnore]
    public bool IsFirstRun { get; private set; }

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), Json) ?? new AppSettings();
        }
        catch { /* corrupt file: start fresh */ }
        var s = new AppSettings { IsFirstRun = true };
        s.Save();
        return s;
    }

    public void Save()
    {
        Directory.CreateDirectory(Dir);
        var tmp = FilePath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(this, Json));
        File.Move(tmp, FilePath, true);
    }
}
