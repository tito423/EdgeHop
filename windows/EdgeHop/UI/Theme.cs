using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace EdgeHop.UI;

/// <summary>Colours, fonts and drawing helpers for the dark "glass" look.</summary>
internal static class Theme
{
    // ---- palette
    public static readonly Color Bg = Color.FromArgb(10, 13, 26);
    public static readonly Color Sidebar = Color.FromArgb(14, 18, 36);
    public static readonly Color Card = Color.FromArgb(20, 26, 48);
    public static readonly Color CardHover = Color.FromArgb(27, 34, 61);
    public static readonly Color Border = Color.FromArgb(37, 46, 80);
    public static readonly Color Input = Color.FromArgb(13, 17, 33);
    public static readonly Color Text = Color.FromArgb(229, 231, 235);
    public static readonly Color TextDim = Color.FromArgb(148, 163, 184);
    public static readonly Color TextFaint = Color.FromArgb(100, 113, 140);
    public static readonly Color Success = Color.FromArgb(16, 185, 129);
    public static readonly Color Warning = Color.FromArgb(245, 158, 11);
    public static readonly Color Danger = Color.FromArgb(239, 68, 68);

    public static readonly (string Name, Color A, Color B)[] Accents =
    [
        ("نيلي", Color.FromArgb(99, 102, 241), Color.FromArgb(139, 92, 246)),
        ("أزرق", Color.FromArgb(37, 99, 235), Color.FromArgb(6, 182, 212)),
        ("أخضر", Color.FromArgb(16, 185, 129), Color.FromArgb(132, 204, 22)),
        ("وردي", Color.FromArgb(236, 72, 153), Color.FromArgb(244, 114, 182)),
        ("برتقالي", Color.FromArgb(249, 115, 22), Color.FromArgb(234, 179, 8)),
        ("أحمر", Color.FromArgb(239, 68, 68), Color.FromArgb(249, 115, 22)),
    ];

    private static int _accent;
    public static int AccentIndex
    {
        get => _accent;
        set { _accent = Math.Clamp(value, 0, Accents.Length - 1); AccentChanged?.Invoke(); }
    }
    public static event Action? AccentChanged;
    public static Color Accent => Accents[_accent].A;
    public static Color Accent2 => Accents[_accent].B;

    // ---- scale & fonts
    public static float Scale { get; set; } = 1f;
    public static int S(float v) => (int)Math.Round(v * Scale);

    private static readonly string UiFamily = Pick("Segoe UI");
    private static readonly string MonoFamily = Pick("Cascadia Mono", "Consolas");
    public static readonly string IconFamily = Pick("Segoe Fluent Icons", "Segoe MDL2 Assets");

    private static string Pick(params string[] names)
    {
        using var fonts = new InstalledFontCollection();
        foreach (var n in names)
            if (fonts.Families.Any(f => f.Name.Equals(n, StringComparison.OrdinalIgnoreCase))) return n;
        return "Segoe UI";
    }

    private static readonly Dictionary<(string, float, FontStyle), Font> FontCache = new();
    public static Font Font(float size, FontStyle style = FontStyle.Regular) => Get(UiFamily, size, style);
    public static Font Mono(float size) => Get(MonoFamily, size, FontStyle.Regular);
    public static Font Icon(float size) => Get(IconFamily, size, FontStyle.Regular);
    private static Font Get(string fam, float size, FontStyle st)
    {
        lock (FontCache)
        {
            if (!FontCache.TryGetValue((fam, size, st), out var f)) FontCache[(fam, size, st)] = f = new Font(fam, size, st);
            return f;
        }
    }

    // ---- glyphs (Segoe Fluent Icons / MDL2)
    public const string GHome = "", GDevices = "", GSettings = "", GNetwork = "", GSearch = "",
        GRefresh = "", GCopy = "", GSave = "", GShield = "", GPause = "", GPlay = "",
        GMouse = "", GPhone = "", GPc = "", GBack = "", GDelete = "", GLink = "",
        GWarning = "", GCheck = "", GArrange = "", GAdd = "", GClose = "", GKeyboard = "",
        GClipboard = "", GKey = "", GHome2 = "", GInfo = "", GBug = "", GWifi = "", GSync = "";

    // ---- helpers
    public static GraphicsPath Round(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        if (d <= 0.5f) { path.AddRectangle(r); return path; }
        path.AddArc(r.Left, r.Top, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void HighQuality(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
    }

    public static LinearGradientBrush AccentBrush(RectangleF r, float angle = 0f) =>
        new(new RectangleF(r.X - 1, r.Y - 1, r.Width + 2, r.Height + 2), Accent, Accent2, angle);

    public static Color Mix(Color a, Color b, float t) => Color.FromArgb(
        (int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));

    public static Color WithAlpha(Color c, int a) => Color.FromArgb(Math.Clamp(a, 0, 255), c);

    /// <summary>Right-to-left text (Arabic), right aligned by default.</summary>
    public const TextFormatFlags Rtl = TextFormatFlags.RightToLeft | TextFormatFlags.Right | TextFormatFlags.NoPrefix;

    public static void DrawText(Graphics g, string text, Font font, Rectangle r, Color c, TextFormatFlags extra = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis)
        => TextRenderer.DrawText(g, text, font, r, c, Rtl | extra);

    public static void DrawIcon(Graphics g, string glyph, float size, Rectangle r, Color c)
        => TextRenderer.DrawText(g, glyph, Icon(size), r, c,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);

    // ---- window chrome (Windows 10 1809+ / 11)
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(nint hwnd, int attr, ref int value, int size);

    public static void DarkTitleBar(nint hwnd)
    {
        int on = 1;
        if (DwmSetWindowAttribute(hwnd, 20, ref on, 4) != 0) DwmSetWindowAttribute(hwnd, 19, ref on, 4);
        int caption = ColorTranslator.ToWin32(Sidebar);
        DwmSetWindowAttribute(hwnd, 35, ref caption, 4); // DWMWA_CAPTION_COLOR (Windows 11)
        int text = ColorTranslator.ToWin32(Text);
        DwmSetWindowAttribute(hwnd, 36, ref text, 4); // DWMWA_TEXT_COLOR
        int corner = 2;
        DwmSetWindowAttribute(hwnd, 33, ref corner, 4); // rounded corners
    }
}
