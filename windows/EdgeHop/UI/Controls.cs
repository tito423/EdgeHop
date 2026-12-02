using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using EdgeHop.Core;
using static EdgeHop.UI.Theme;
using Timer = System.Windows.Forms.Timer;

namespace EdgeHop.UI;

/// <summary>Base for owner-drawn, flicker-free, transparent-backed controls.</summary>
internal abstract class Gfx : Control
{
    protected bool Hover, Down;

    protected Gfx()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
        BackColor = Color.Transparent;
        ForeColor = Theme.Text;
        Font = Theme.Font(10f);
    }

    protected override void OnMouseEnter(EventArgs e) { Hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { Hover = false; Down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { Down = true; Invalidate(); } base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { Down = false; Invalidate(); base.OnMouseUp(e); }
}

// =====================================================================================
// containers
// =====================================================================================

/// <summary>Vertical stack that stretches every child to its own width (heights stay free).</summary>
internal class VBox : FlowLayoutPanel
{
    public VBox()
    {
        FlowDirection = FlowDirection.TopDown;
        WrapContents = false;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        BackColor = Color.Transparent;
        Margin = Padding.Empty;
        Padding = Padding.Empty;
        DoubleBuffered = true;
    }

    protected virtual int InnerWidth => Width - Padding.Horizontal;

    public void FitChildren()
    {
        int w = Math.Max(10, InnerWidth);
        foreach (Control c in Controls)
        {
            if (c.Tag as string == "auto") continue;
            int cw = w - c.Margin.Horizontal;
            if (!c.AutoSize)
            {
                // Fixed-height control: only the width follows (a MaximumSize height of 0 would clamp it to 0).
                if (c.Width != cw) c.Width = cw;
            }
            else if (c.MinimumSize.Width != cw || c.MaximumSize.Width != cw)
            {
                // Auto-sized (labels, rows, cards): pin the width so text wraps and the height grows.
                c.MinimumSize = new Size(cw, 0);
                c.MaximumSize = new Size(cw, 0);
            }
        }
    }

    protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); FitChildren(); }
    protected override void OnControlAdded(ControlEventArgs e) { base.OnControlAdded(e); FitChildren(); }
}

/// <summary>Scrolling page body.</summary>
internal sealed class Page : VBox
{
    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] private static extern int SetWindowTheme(nint hwnd, string app, string? id);

    public Page()
    {
        AutoSize = false;
        AutoScroll = true;
        Dock = DockStyle.Fill;
        BackColor = Theme.Bg;
        Padding = new Padding(S(28), S(24), S(28), S(28));
    }

    protected override int InnerWidth => ClientSize.Width - Padding.Horizontal - SystemInformation.VerticalScrollBarWidth;

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        SetWindowTheme(Handle, "DarkMode_Explorer", null); // dark scrollbars
    }
}

/// <summary>Horizontal right-to-left row that wraps.</summary>
internal sealed class HBox : FlowLayoutPanel
{
    public HBox(params Control[] items)
    {
        FlowDirection = FlowDirection.RightToLeft;
        WrapContents = true;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        BackColor = Color.Transparent;
        Margin = new Padding(0, S(4), 0, S(4));
        Padding = Padding.Empty;
        foreach (var c in items) { c.Margin = new Padding(S(8), S(2), 0, S(2)); Controls.Add(c); }
    }
}

/// <summary>Rounded card with an optional header (glyph + title + subtitle).</summary>
internal sealed class Card : Panel
{
    public readonly VBox Body = new();
    private readonly string _title, _subtitle, _glyph;
    public Color? Stroke { get; set; }
    public Color Fill { get; set; } = Theme.Card;
    private int HeaderH => _title.Length == 0 ? 0 : (_subtitle.Length == 0 ? S(36) : S(56));

    public Card(string title = "", string subtitle = "", string glyph = "")
    {
        _title = title; _subtitle = subtitle; _glyph = glyph;
        SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        BackColor = Color.Transparent;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Margin = new Padding(0, 0, 0, S(18));
        Padding = new Padding(S(22), S(20) + HeaderH, S(22), S(18));
        Body.Location = new Point(Padding.Left, Padding.Top);
        Controls.Add(Body);
    }

    public Card Add(params Control[] items)
    {
        foreach (var c in items) Body.Controls.Add(c);
        return this;
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        int w = Width - Padding.Horizontal;
        if (Body.MinimumSize.Width != w) { Body.MinimumSize = new Size(w, 0); Body.MaximumSize = new Size(w, 0); Body.Width = w; }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        HighQuality(g);
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = Round(r, S(16));
        using (var b = new LinearGradientBrush(r, Fill, Mix(Fill, Theme.Bg, 0.35f), 90f)) g.FillPath(b, path);
        using (var p = new Pen(Stroke ?? Theme.Border, Stroke == null ? 1f : 1.5f)) g.DrawPath(p, path);
        if (_title.Length == 0) return;
        int x = Width - S(22);
        if (_glyph.Length > 0)
        {
            var ir = new Rectangle(x - S(34), S(20), S(34), S(34));
            using (var ip = Round(ir, S(10)))
            using (var ib = new SolidBrush(WithAlpha(Stroke ?? Theme.Accent, 38))) g.FillPath(ib, ip);
            DrawIcon(g, _glyph, 13f, ir, Stroke ?? Theme.Accent2);
            x -= S(46);
        }
        DrawText(g, _title, Theme.Font(12.5f, FontStyle.Bold), new Rectangle(S(16), S(16), x - S(16), S(26)), Theme.Text);
        if (_subtitle.Length > 0)
            DrawText(g, _subtitle, Theme.Font(9.5f), new Rectangle(S(16), S(42), x - S(16), S(22)), Theme.TextDim);
    }
}

/// <summary>Wrapping RTL label.</summary>
internal sealed class Lbl : Label
{
    public Lbl(string text, float size = 10f, Color? color = null, FontStyle style = FontStyle.Regular)
    {
        Text = text;
        Font = Theme.Font(size, style);
        ForeColor = color ?? Theme.TextDim;
        BackColor = Color.Transparent;
        AutoSize = true;
        RightToLeft = RightToLeft.Yes;
        TextAlign = ContentAlignment.TopLeft; // mirrored to the right by RightToLeft
        Margin = new Padding(0, S(2), 0, S(6));
        UseMnemonic = false;
    }
}

// =====================================================================================
// buttons & inputs
// =====================================================================================

internal enum BtnKind { Primary, Secondary, Ghost, Danger, Chip }

internal sealed class ModernButton : Gfx
{
    private BtnKind _kind;
    private string _glyph = "";
    public BtnKind Kind { get => _kind; set { _kind = value; Invalidate(); } }
    public string Glyph { get => _glyph; set { _glyph = value ?? ""; Invalidate(); } }

    public ModernButton(string text, string glyph = "", BtnKind kind = BtnKind.Primary, Action? onClick = null)
    {
        _glyph = glyph;
        _kind = kind;
        Text = text;
        Cursor = Cursors.Hand;
        TabStop = true;
        Font = Theme.Font(kind == BtnKind.Chip ? 9.5f : 10f, kind == BtnKind.Primary ? FontStyle.Bold : FontStyle.Regular);
        if (onClick != null) Click += (_, _) => onClick();
        Size = GetPreferredSize(Size.Empty);
        Theme.AccentChanged += Invalidate;
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        var ts = TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPadding);
        int w = ts.Width + S(Kind == BtnKind.Chip ? 24 : 36) + (Glyph.Length > 0 ? S(Text.Length > 0 ? 26 : 4) : 0);
        return new Size(w, S(Kind == BtnKind.Chip ? 32 : 40));
    }

    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Size = GetPreferredSize(Size.Empty); Invalidate(); }
    protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Enter or Keys.Space) { OnClick(EventArgs.Empty); e.Handled = true; }
        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        HighQuality(g);
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = Round(r, Kind == BtnKind.Chip ? r.Height / 2 : S(11));
        Color fg;
        bool on = Enabled;
        switch (Kind)
        {
            case BtnKind.Primary when on:
                using (var b = AccentBrush(r)) g.FillPath(b, path);
                if (Hover) using (var h = new SolidBrush(Color.FromArgb(Down ? 0 : 28, Color.White))) g.FillPath(h, path);
                if (Down) using (var d = new SolidBrush(Color.FromArgb(40, Color.Black))) g.FillPath(d, path);
                fg = Color.White;
                break;
            case BtnKind.Ghost:
                if (on && Hover) using (var h = new SolidBrush(WithAlpha(Theme.Accent, Down ? 60 : 34))) g.FillPath(h, path);
                fg = on ? Mix(Theme.Accent, Color.White, 0.35f) : Theme.TextFaint;
                break;
            case BtnKind.Danger:
                using (var b = new SolidBrush(WithAlpha(Theme.Danger, on ? (Hover ? 70 : 40) : 20))) g.FillPath(b, path);
                using (var p = new Pen(WithAlpha(Theme.Danger, on ? 160 : 60))) g.DrawPath(p, path);
                fg = on ? Color.FromArgb(254, 202, 202) : Theme.TextFaint;
                break;
            default: // Secondary, Chip, disabled primary
                using (var b = new SolidBrush(on && Hover ? Mix(Theme.CardHover, Color.White, Down ? 0.02f : 0.06f) : (Kind == BtnKind.Chip ? Theme.Input : Theme.CardHover)))
                    g.FillPath(b, path);
                using (var p = new Pen(on && Hover ? WithAlpha(Theme.Accent, 150) : Theme.Border)) g.DrawPath(p, path);
                fg = on ? (Kind == BtnKind.Chip ? Theme.TextDim : Theme.Text) : Theme.TextFaint;
                break;
        }
        if (Focused && ShowFocusCues)
            using (var p = new Pen(WithAlpha(Theme.Accent2, 200), 2f)) g.DrawPath(p, path);

        var ts = TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPadding);
        int gw = Glyph.Length > 0 ? S(18) : 0, gap = Glyph.Length > 0 && Text.Length > 0 ? S(8) : 0;
        int total = ts.Width + gw + gap;
        int right = (Width + total) / 2;
        if (gw > 0) DrawIcon(g, Glyph, Kind == BtnKind.Chip ? 9f : 11f, new Rectangle(right - gw, 0, gw, Height), fg);
        if (Text.Length > 0)
            TextRenderer.DrawText(g, Text, Font, new Rectangle(right - gw - gap - ts.Width - S(2), 0, ts.Width + S(4), Height), fg,
                TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.RightToLeft);
    }
}

/// <summary>Rounded text field (single or multi line).</summary>
internal sealed class InputBox : Panel
{
    public readonly TextBox Box;

    public InputBox(string placeholder = "", bool mono = false, bool rtl = true, bool multiline = false, int width = 220, int height = 0)
    {
        SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        BackColor = Color.Transparent;
        Box = new TextBox
        {
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Input,
            ForeColor = Theme.Text,
            Font = mono ? Theme.Mono(multiline ? 9f : 11.5f) : Theme.Font(10.5f),
            RightToLeft = rtl ? RightToLeft.Yes : RightToLeft.No,
            PlaceholderText = placeholder,
            Multiline = multiline,
            Dock = DockStyle.Fill,
        };
        if (multiline) { Box.ScrollBars = ScrollBars.Vertical; Box.WordWrap = true; }
        Controls.Add(Box);
        Size = new Size(S(width), multiline ? S(height) : S(42));
        int padV = multiline ? S(10) : Math.Max(S(4), (Height - Box.PreferredHeight) / 2);
        Padding = new Padding(S(12), padV, S(12), multiline ? S(10) : 0);
        Box.GotFocus += (_, _) => Invalidate();
        Box.LostFocus += (_, _) => Invalidate();
        Margin = new Padding(S(8), S(2), 0, S(2));
    }

    [System.Diagnostics.CodeAnalysis.AllowNull]
    public override string Text { get => Box.Text; set => Box.Text = value ?? ""; }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        HighQuality(g);
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = Round(r, S(11));
        using (var b = new SolidBrush(Theme.Input)) g.FillPath(b, path);
        using var p = new Pen(Box.Focused ? Theme.Accent : Theme.Border, Box.Focused ? 1.6f : 1f);
        g.DrawPath(p, path);
    }
}

/// <summary>Settings row: title + description on the right, animated switch on the left.</summary>
internal sealed class ToggleRow : Gfx
{
    private readonly string _title, _desc;
    private bool _checked;
    private float _t;
    private readonly Timer _anim = new() { Interval = 15 };
    public event Action<bool>? Changed;

    public ToggleRow(string title, string desc, bool value, Action<bool>? onChange = null)
    {
        _title = title; _desc = desc; _checked = value; _t = value ? 1 : 0;
        Cursor = Cursors.Hand;
        Margin = new Padding(0, 0, 0, S(2));
        Height = S(56);
        if (onChange != null) Changed += onChange;
        _anim.Tick += (_, _) =>
        {
            _t += (_checked ? 1 : -1) * 0.16f;
            if (_t <= 0 || _t >= 1) { _t = Math.Clamp(_t, 0, 1); _anim.Stop(); }
            Invalidate();
        };
        Theme.AccentChanged += Invalidate;
    }

    public bool Checked
    {
        get => _checked;
        set { if (_checked == value) return; _checked = value; _anim.Start(); }
    }

    private int TextWidth => Width - S(84);

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        int h = S(14) + TextRenderer.MeasureText("ا", Theme.Font(10.5f, FontStyle.Bold)).Height + S(14);
        if (_desc.Length > 0)
            h += TextRenderer.MeasureText(_desc, Theme.Font(9.5f), new Size(Math.Max(50, TextWidth), int.MaxValue),
                TextFormatFlags.WordBreak | Rtl).Height + S(2);
        h = Math.Max(h, S(52));
        if (Height != h) Height = h;
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        Checked = !_checked;
        Changed?.Invoke(_checked);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        HighQuality(g);
        if (Hover)
            using (var path = Round(new RectangleF(0, 0, Width - 1, Height - 1), S(12)))
            using (var b = new SolidBrush(WithAlpha(Color.White, 8))) g.FillPath(b, path);

        // switch
        var sr = new RectangleF(S(12), (Height - S(26)) / 2f, S(48), S(26));
        using (var tp = Round(sr, sr.Height / 2))
        {
            if (_t > 0)
                using (var on = AccentBrush(sr)) g.FillPath(on, tp);
            using (var off = new SolidBrush(WithAlpha(Theme.Input, (int)(255 * (1 - _t))))) g.FillPath(off, tp);
            using var p = new Pen(Mix(Theme.Border, Theme.Accent, _t));
            g.DrawPath(p, tp);
        }
        float d = S(20);
        float kx = sr.Left + S(3) + (sr.Width - d - S(6)) * _t;
        using (var shadow = new SolidBrush(Color.FromArgb(60, 0, 0, 0))) g.FillEllipse(shadow, kx, sr.Top + S(4), d, d);
        using (var knob = new SolidBrush(Mix(Theme.TextDim, Color.White, _t))) g.FillEllipse(knob, kx, sr.Top + S(3), d, d);

        // text
        var tf = Theme.Font(10.5f, FontStyle.Bold);
        int th = TextRenderer.MeasureText("ا", tf).Height;
        int x = S(76);
        DrawText(g, _title, tf, new Rectangle(x, S(12), Width - x - S(12), th), Theme.Text, TextFormatFlags.Top | TextFormatFlags.EndEllipsis);
        if (_desc.Length > 0)
            TextRenderer.DrawText(g, _desc, Theme.Font(9.5f), new Rectangle(x, S(14) + th, Width - x - S(12), Height), Theme.TextDim,
                Rtl | TextFormatFlags.WordBreak | TextFormatFlags.Top);
    }
}

/// <summary>Labelled slider that fills from the right (RTL).</summary>
internal sealed class SliderRow : Gfx
{
    private readonly string _title;
    private readonly double _min, _max, _step;
    private readonly Func<double, string> _format;
    private double _value;
    private bool _drag;
    public event Action<double>? Changed;
    public event Action<double>? Committed;

    public SliderRow(string title, double min, double max, double step, double value, Func<double, string> format)
    {
        _title = title; _min = min; _max = max; _step = step; _format = format;
        _value = Math.Clamp(value, min, max);
        Height = S(70);
        Margin = new Padding(0, 0, 0, S(4));
        Cursor = Cursors.Hand;
        Theme.AccentChanged += Invalidate;
    }

    public double Value
    {
        get => _value;
        set { _value = Math.Clamp(value, _min, _max); Invalidate(); }
    }

    private RectangleF Track => new(S(14), S(46), Width - S(28), S(6));
    private float Frac => (float)((_value - _min) / (_max - _min));

    private void SetFromX(int x)
    {
        var t = Track;
        double f = Math.Clamp((t.Right - x) / t.Width, 0, 1); // right = min
        double v = _min + f * (_max - _min);
        v = Math.Round(v / _step) * _step;
        v = Math.Clamp(v, _min, _max);
        if (Math.Abs(v - _value) < 1e-9) return;
        _value = v;
        Invalidate();
        Changed?.Invoke(v);
    }

    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { _drag = true; Capture = true; SetFromX(e.X); } }
    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (_drag) SetFromX(e.X); }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (!_drag) return;
        _drag = false;
        Capture = false;
        Committed?.Invoke(_value);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        HighQuality(g);
        DrawText(g, _title, Theme.Font(10.5f, FontStyle.Bold), new Rectangle(S(110), S(8), Width - S(122), S(26)), Theme.Text);

        var val = _format(_value);
        var vf = Theme.Font(9.5f, FontStyle.Bold);
        int vw = TextRenderer.MeasureText(val, vf).Width + S(18);
        var vr = new RectangleF(S(12), S(8), vw, S(26));
        using (var vp = Round(vr, S(13)))
        using (var vb = new SolidBrush(WithAlpha(Theme.Accent, 45))) g.FillPath(vb, vp);
        TextRenderer.DrawText(g, val, vf, Rectangle.Round(vr), Mix(Theme.Accent2, Color.White, 0.5f),
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

        var t = Track;
        using (var tp = Round(t, t.Height / 2))
        using (var tb = new SolidBrush(Theme.Input)) g.FillPath(tb, tp);
        float fx = t.Right - t.Width * Frac;
        var filled = new RectangleF(fx, t.Top, t.Right - fx, t.Height);
        if (filled.Width > 1)
            using (var fp = Round(filled, t.Height / 2))
            using (var fb = AccentBrush(t, 180f)) g.FillPath(fb, fp);
        float d = S(Hover || _drag ? 20 : 18);
        var knob = new RectangleF(fx - d / 2, t.Top + t.Height / 2 - d / 2, d, d);
        using (var glow = new SolidBrush(WithAlpha(Theme.Accent, Hover || _drag ? 70 : 0))) g.FillEllipse(glow, RectangleF.Inflate(knob, S(5), S(5)));
        using (var kb = new SolidBrush(Color.White)) g.FillEllipse(kb, knob);
        using (var kp = new Pen(Theme.Accent, 2f)) g.DrawEllipse(kp, knob);
    }
}

/// <summary>Sidebar navigation entry.</summary>
internal sealed class NavButton : Gfx
{
    public string Glyph { get; }
    private bool _selected;
    public bool Selected { get => _selected; set { _selected = value; Invalidate(); } }

    public NavButton(string text, string glyph)
    {
        Text = text; Glyph = glyph;
        Height = S(46);
        Cursor = Cursors.Hand;
        Font = Theme.Font(10.5f, FontStyle.Bold);
        Margin = new Padding(0, 0, 0, S(4));
        Theme.AccentChanged += Invalidate;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        HighQuality(g);
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = Round(r, S(12));
        if (_selected)
        {
            using var b = new LinearGradientBrush(r, WithAlpha(Theme.Accent, 70), WithAlpha(Theme.Accent2, 18), 180f);
            g.FillPath(b, path);
            using var bar = Round(new RectangleF(Width - S(5), S(11), S(4), Height - S(22)), S(2));
            using var bb = AccentBrush(r, 90f);
            g.FillPath(bb, bar);
        }
        else if (Hover)
        {
            using var b = new SolidBrush(WithAlpha(Color.White, 10));
            g.FillPath(b, path);
        }
        var fg = _selected ? Color.White : Hover ? Theme.Text : Theme.TextDim;
        DrawIcon(g, Glyph, 12f, new Rectangle(Width - S(48), 0, S(34), Height), _selected ? Mix(Theme.Accent2, Color.White, 0.3f) : fg);
        DrawText(g, Text, Font, new Rectangle(S(8), 0, Width - S(60), Height), fg);
    }
}

/// <summary>Row of colour circles.</summary>
internal sealed class Swatches : Gfx
{
    private int _selected;
    public event Action<int>? Selected;

    public Swatches(int selected)
    {
        _selected = selected;
        Height = S(48);
        Cursor = Cursors.Hand;
        Tag = "auto";
        Width = S(16 + Theme.Accents.Length * 44);
    }

    private Rectangle Dot(int i) => new(Width - S(44) * (i + 1), S(6), S(36), S(36));

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        for (int i = 0; i < Theme.Accents.Length; i++)
            if (Dot(i).Contains(e.Location)) { _selected = i; Invalidate(); Selected?.Invoke(i); }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        HighQuality(g);
        for (int i = 0; i < Theme.Accents.Length; i++)
        {
            var r = Dot(i);
            var inner = Rectangle.Inflate(r, -S(5), -S(5));
            using (var b = new LinearGradientBrush(inner, Theme.Accents[i].A, Theme.Accents[i].B, 45f)) g.FillEllipse(b, inner);
            if (i == _selected)
            {
                using var p = new Pen(Color.White, 2f);
                g.DrawEllipse(p, Rectangle.Inflate(r, -S(1), -S(1)));
            }
        }
    }
}

// =====================================================================================
// home widgets
// =====================================================================================

internal enum HeroState { Connected, Searching, Warning, Paused }

/// <summary>Gradient status banner with a pulsing status dot.</summary>
internal sealed class HeroBanner : Gfx
{
    private readonly Timer _pulse = new() { Interval = 40 };
    private float _phase;
    public string Title { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public HeroState State { get; set; } = HeroState.Searching;
    public string[] Chips { get; set; } = [];

    public HeroBanner()
    {
        Height = S(176);
        Margin = new Padding(0, 0, 0, S(18));
        _pulse.Tick += (_, _) =>
        {
            _phase = (_phase + 0.05f) % 1f;
            Invalidate(new Rectangle(0, 0, S(220), S(64)));
        };
        _pulse.Start();
        Theme.AccentChanged += Invalidate;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        HighQuality(g);
        var r = new RectangleF(0, 0, Width - 1, Height - 1);
        using var path = Round(r, S(20));
        using (var b = new LinearGradientBrush(r, Theme.Accent, Theme.Accent2, 200f)) g.FillPath(b, path);
        // soft decorative circles
        var clip = g.Clip;
        g.SetClip(path);
        using (var c1 = new SolidBrush(Color.FromArgb(26, Color.White))) g.FillEllipse(c1, -S(60), -S(90), S(260), S(260));
        using (var c2 = new SolidBrush(Color.FromArgb(18, Color.White))) g.FillEllipse(c2, S(120), Height - S(70), S(180), S(180));
        using (var c3 = new SolidBrush(Color.FromArgb(30, Color.Black))) g.FillEllipse(c3, Width - S(150), -S(120), S(260), S(260));
        g.Clip = clip;

        // big glyph
        var gr = new Rectangle(Width - S(112), S(32), S(80), S(80));
        using (var gb = new SolidBrush(Color.FromArgb(40, Color.White))) g.FillEllipse(gb, gr);
        DrawIcon(g, State switch { HeroState.Connected => GLink, HeroState.Warning => GWarning, HeroState.Paused => GPause, _ => GWifi },
            26f, gr, Color.White);

        int tx = S(24), tw = Width - S(140) - tx;
        DrawText(g, Title, Theme.Font(19f, FontStyle.Bold), new Rectangle(tx, S(34), tw, S(44)), Color.White);
        TextRenderer.DrawText(g, Subtitle, Theme.Font(10.5f), new Rectangle(tx, S(78), tw, S(44)), Color.FromArgb(230, Color.White),
            Rtl | TextFormatFlags.WordBreak | TextFormatFlags.Top | TextFormatFlags.EndEllipsis);

        // chips (bottom, right-to-left)
        int cx = Width - S(140);
        var cf = Theme.Font(9.5f, FontStyle.Bold);
        foreach (var chip in Chips)
        {
            int cw = TextRenderer.MeasureText(chip, cf).Width + S(22);
            var cr = new RectangleF(cx - cw, Height - S(46), cw, S(28));
            if (cr.Left < S(200)) break;
            using (var cp = Round(cr, S(14)))
            using (var cb = new SolidBrush(Color.FromArgb(46, Color.White))) g.FillPath(cb, cp);
            TextRenderer.DrawText(g, chip, cf, Rectangle.Round(cr), Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            cx -= cw + S(8);
        }

        // status pill, top-left
        var (label, dot) = State switch
        {
            HeroState.Connected => ("متصل", Theme.Success),
            HeroState.Warning => ("محتاج انتباه", Theme.Warning),
            HeroState.Paused => ("متوقف مؤقتًا", Theme.TextDim),
            _ => ("بيدوّر", Color.FromArgb(253, 224, 71)),
        };
        var pf = Theme.Font(9.5f, FontStyle.Bold);
        int pw = TextRenderer.MeasureText(label, pf).Width + S(40);
        var pr = new RectangleF(S(20), S(18), pw, S(28));
        using (var pp = Round(pr, S(14)))
        using (var pb = new SolidBrush(Color.FromArgb(70, Color.Black))) g.FillPath(pb, pp);
        float pulse = State is HeroState.Searching or HeroState.Connected ? (float)(0.5 + 0.5 * Math.Sin(_phase * Math.PI * 2)) : 0;
        float dr = S(8);
        var dc = new RectangleF(pr.Right - S(20), pr.Top + (pr.Height - dr) / 2, dr, dr);
        using (var halo = new SolidBrush(WithAlpha(dot, (int)(90 * pulse)))) g.FillEllipse(halo, RectangleF.Inflate(dc, S(4) * pulse + 1, S(4) * pulse + 1));
        using (var db = new SolidBrush(dot)) g.FillEllipse(db, dc);
        TextRenderer.DrawText(g, label, pf, new Rectangle((int)pr.Left + S(8), (int)pr.Top, (int)pr.Width - S(32), (int)pr.Height), Color.White,
            TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.RightToLeft | TextFormatFlags.NoPrefix);
    }

    protected override void Dispose(bool disposing) { if (disposing) _pulse.Dispose(); base.Dispose(disposing); }
}

internal sealed record DeviceRow(string Id, string Name, DeviceOs Os, string State, Color StateColor, string Address, double RttMs, bool Online, bool Active);

/// <summary>Owner-drawn list of devices.</summary>
internal sealed class DeviceList : Gfx
{
    private List<DeviceRow> _rows = [];
    private int _hover = -1;
    public string EmptyText { get; set; } = "";
    public event Action<DeviceRow, Point>? RowMenu;
    public event Action<DeviceRow>? RowClick;

    private int RowH => S(72);
    private int Gap => S(10);

    public DeviceList() { Height = S(120); Margin = new Padding(0, S(4), 0, S(8)); }

    public void SetRows(List<DeviceRow> rows)
    {
        if (rows.SequenceEqual(_rows)) return;
        _rows = rows;
        int h = rows.Count == 0 ? S(120) : rows.Count * (RowH + Gap);
        if (Height != h) Height = h;
        Invalidate();
    }

    private int IndexAt(Point p) => p.Y / (RowH + Gap) is var i && i < _rows.Count && p.Y % (RowH + Gap) < RowH ? i : -1;

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int i = IndexAt(e.Location);
        Cursor = i >= 0 ? Cursors.Hand : Cursors.Default;
        if (i != _hover) { _hover = i; Invalidate(); }
    }

    protected override void OnMouseLeave(EventArgs e) { _hover = -1; base.OnMouseLeave(e); }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        int i = IndexAt(e.Location);
        if (i < 0) return;
        if (e.Button == MouseButtons.Right) RowMenu?.Invoke(_rows[i], PointToScreen(e.Location));
        else if (e.Button == MouseButtons.Left) RowClick?.Invoke(_rows[i]);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        HighQuality(g);
        if (_rows.Count == 0)
        {
            var er = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using var ep = Round(er, S(14));
            using (var pen = new Pen(Theme.Border) { DashStyle = DashStyle.Dash }) g.DrawPath(pen, ep);
            DrawIcon(g, GDevices, 22f, new Rectangle(0, S(16), Width, S(44)), Theme.TextFaint);
            TextRenderer.DrawText(g, EmptyText, Theme.Font(10f), new Rectangle(S(20), S(60), Width - S(40), S(52)), Theme.TextDim,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.RightToLeft | TextFormatFlags.NoPrefix);
            return;
        }
        for (int i = 0; i < _rows.Count; i++)
        {
            var d = _rows[i];
            var r = new RectangleF(0.5f, i * (RowH + Gap) + 0.5f, Width - 1.5f, RowH - 1);
            using var path = Round(r, S(14));
            using (var b = new SolidBrush(i == _hover ? Theme.CardHover : Color.FromArgb(16, 21, 40))) g.FillPath(b, path);
            using (var p = new Pen(d.Active ? Theme.Accent : Theme.Border, d.Active ? 1.6f : 1f)) g.DrawPath(p, path);

            // OS badge
            var br = new RectangleF(r.Right - S(60), r.Top + (RowH - S(44)) / 2f, S(44), S(44));
            using (var bp = Round(br, S(13)))
            {
                if (d.Online) { using var bb = AccentBrush(br, 45f); g.FillPath(bb, bp); }
                else { using var bb = new SolidBrush(Theme.Border); g.FillPath(bb, bp); }
            }
            DrawIcon(g, d.Os == DeviceOs.Android ? GPhone : GPc, 14f, Rectangle.Round(br), d.Online ? Color.White : Theme.TextDim);
            // online dot
            var od = new RectangleF(br.Left - S(2), br.Bottom - S(12), S(12), S(12));
            using (var ob = new SolidBrush(Theme.Card)) g.FillEllipse(ob, RectangleF.Inflate(od, S(2), S(2)));
            using (var ob = new SolidBrush(d.Online ? Theme.Success : d.StateColor)) g.FillEllipse(ob, od);

            int tx = S(110), tr = (int)br.Left - S(14);
            DrawText(g, d.Name, Theme.Font(11f, FontStyle.Bold), new Rectangle(tx, (int)r.Top + S(12), tr - tx, S(26)), Theme.Text);
            var sub = d.Address.Length > 0 ? $"{d.State}  •  {d.Address}" : d.State;
            DrawText(g, sub, Theme.Font(9.5f), new Rectangle(tx, (int)r.Top + S(38), tr - tx, S(22)), d.StateColor);

            if (d.Online && d.RttMs >= 0)
            {
                var c = d.RttMs < 10 ? Theme.Success : d.RttMs < 40 ? Theme.Warning : Theme.Danger;
                var txt = $"{d.RttMs:0} ms";
                var f = Theme.Font(9f, FontStyle.Bold);
                int w = TextRenderer.MeasureText(txt, f).Width + S(20);
                var cr = new RectangleF(r.Left + S(16), r.Top + (RowH - S(26)) / 2f, w, S(26));
                using var cp = Round(cr, S(13));
                using (var cb = new SolidBrush(WithAlpha(c, 40))) g.FillPath(cb, cp);
                TextRenderer.DrawText(g, txt, f, Rectangle.Round(cr), Mix(c, Color.White, 0.3f),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }
    }
}

/// <summary>Dark context menus.</summary>
internal sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
{
    public DarkMenuRenderer() : base(new Colors()) { RoundedEdges = true; }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = e.Item.Enabled ? Theme.Text : Theme.TextFaint;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) { e.ArrowColor = Theme.TextDim; base.OnRenderArrow(e); }

    private sealed class Colors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => Theme.Card;
        public override Color MenuBorder => Theme.Border;
        public override Color MenuItemBorder => Theme.Accent;
        public override Color MenuItemSelected => Theme.CardHover;
        public override Color MenuItemSelectedGradientBegin => Theme.CardHover;
        public override Color MenuItemSelectedGradientEnd => Theme.CardHover;
        public override Color ImageMarginGradientBegin => Theme.Card;
        public override Color ImageMarginGradientMiddle => Theme.Card;
        public override Color ImageMarginGradientEnd => Theme.Card;
        public override Color SeparatorDark => Theme.Border;
        public override Color SeparatorLight => Theme.Border;
        public override Color CheckBackground => WithAlpha(Theme.Accent, 80);
        public override Color CheckSelectedBackground => WithAlpha(Theme.Accent, 120);
    }

    public static ContextMenuStrip Menu()
    {
        var m = new ContextMenuStrip
        {
            RightToLeft = RightToLeft.Yes,
            Renderer = new DarkMenuRenderer(),
            Font = Theme.Font(10f),
            ShowImageMargin = false,
            Padding = new Padding(S(4)),
        };
        return m;
    }
}
