using System.Text.Json;
using System.Text.Json.Serialization;
using EdgeHop.Core;
using Microsoft.Win32;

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

    public List<string> ManualPeers { get; set; } = new();
    public bool BlockCorners { get; set; } = true;
    public bool EdgePush { get; set; } = true;
    public bool ClipboardSync { get; set; } = true;

    [JsonIgnore]
    public bool StartWithWindows
    {
        get
        {
            using var k = Registry.CurrentUser.OpenSubKey(RunKey);
            return k?.GetValue("EdgeHop") != null;
        }
        set
        {
            using var k = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) k.SetValue("EdgeHop", $"\"{Environment.ProcessPath}\" --minimized");
            else k.DeleteValue("EdgeHop", false);
        }
    }

    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    private static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "EdgeHop");
    private static readonly string FilePath = Path.Combine(Dir, "settings.json");
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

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
