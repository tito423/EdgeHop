namespace EdgeHop.Core;

/// <summary>Optional diagnostics log, enabled with the EDGEHOP_LOG environment variable (a file path).</summary>
public static class Diag
{
    private static readonly StreamWriter? Writer = Open();
    private static readonly object Gate = new();

    private static StreamWriter? Open()
    {
        var path = Environment.GetEnvironmentVariable("EDGEHOP_LOG");
        if (string.IsNullOrWhiteSpace(path)) return null;
        try { return new StreamWriter(path, append: true) { AutoFlush = true }; }
        catch { return null; }
    }

    public static bool Enabled => Writer != null;

    public static void Log(string message)
    {
        if (Writer == null) return;
        lock (Gate) Writer.WriteLine($"{DateTime.Now:HH:mm:ss.fff} {message}");
    }
}
