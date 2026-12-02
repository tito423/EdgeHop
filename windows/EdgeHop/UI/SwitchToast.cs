using System.Drawing.Drawing2D;
using static EdgeHop.UI.Theme;
using Timer = System.Windows.Forms.Timer;

namespace EdgeHop.UI;

/// <summary>A small click-through bubble that briefly shows where the pointer went.</summary>
internal sealed class SwitchToast : Form
{
    private readonly Timer _timer = new() { Interval = 16 };
    private string _text = "";
    private int _ticks;

    public SwitchToast()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        BackColor = Color.FromArgb(18, 22, 42);
        Opacity = 0;
        DoubleBuffered = true;
        _timer.Tick += (_, _) =>
        {
            _ticks++;
            // fade in 10 frames, hold, fade out 15 frames
            Opacity = _ticks < 10 ? _ticks / 10.0 * 0.96 : _ticks < 70 ? 0.96 : Math.Max(0, 0.96 - (_ticks - 70) / 15.0);
            if (_ticks >= 85) { _timer.Stop(); Hide(); }
        };
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x80 /*TOOLWINDOW*/ | 0x08000000 /*NOACTIVATE*/ | 0x20 /*TRANSPARENT*/ | 0x80000 /*LAYERED*/ | 0x8 /*TOPMOST*/;
            return cp;
        }
    }

    public void Flash(string deviceName, bool home)
    {
        _text = deviceName;
        Glyph = home ? GPc : GMouse;
        var f = Theme.Font(12f, FontStyle.Bold);
        int w = TextRenderer.MeasureText(_text, f).Width + S(90);
        Size = new Size(Math.Max(S(200), w), S(56));
        var wa = Screen.FromPoint(Cursor.Position).WorkingArea;
        Location = new Point(wa.Left + (wa.Width - Width) / 2, wa.Bottom - Height - S(48));
        using (var path = Round(new RectangleF(0, 0, Width, Height), S(28)))
            Region = new Region(path);
        _ticks = 0;
        if (!Visible) Show();
        Invalidate();
        _timer.Start();
    }

    private string Glyph { get; set; } = GMouse;

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        HighQuality(g);
        var r = new RectangleF(0, 0, Width, Height);
        using (var b = new LinearGradientBrush(r, Theme.Accent, Theme.Accent2, 0f)) g.FillRectangle(b, r);
        using (var b = new SolidBrush(Color.FromArgb(40, Color.White))) g.FillEllipse(b, Width - S(50), S(8), S(40), S(40));
        DrawIcon(g, Glyph, 13f, new Rectangle(Width - S(50), S(8), S(40), S(40)), Color.White);
        TextRenderer.DrawText(g, _text, Theme.Font(12f, FontStyle.Bold), new Rectangle(S(20), 0, Width - S(80), Height), Color.White,
            TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.RightToLeft | TextFormatFlags.NoPrefix);
    }
}
