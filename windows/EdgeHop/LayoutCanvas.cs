using System.Drawing.Drawing2D;
using EdgeHop.Core;
using EdgeHop.UI;
using static EdgeHop.UI.Theme;

namespace EdgeHop;

internal sealed record DeviceTile(string Id, string Name, DeviceOs Os, bool Online);

/// <summary>
/// Drag-and-drop arrangement, like Windows' display settings: drop a device on the side of
/// "This PC" where it physically sits. Drop it in the bottom strip to unassign it.
/// </summary>
internal sealed class LayoutCanvas : Control
{
    public Func<IReadOnlyList<DeviceTile>> Devices = () => [];
    public Dictionary<Edge, string> Arrangement = new();
    public event Action? LayoutEdited;
    public Func<string> OwnName = () => Environment.MachineName;

    private string? _dragId;
    private Point _dragPos;
    private Point _grabOffset;

    public LayoutCanvas()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        RightToLeft = RightToLeft.No; // keep left = left
        Font = Theme.Font(10f);
        Height = S(470);
        Margin = new Padding(0, S(4), 0, 0);
        Theme.AccentChanged += Invalidate;
    }

    private const int TileW = 170, TileH = 84;

    private Rectangle CenterRect => new(Width / 2 - S(95), S(120), S(190), S(118));
    private Rectangle StripRect => new(S(4), CenterRect.Bottom + S(TileH) + S(56), Width - S(8), S(104));

    private Rectangle SlotRect(Edge e)
    {
        var c = CenterRect;
        return e switch
        {
            Edge.Left => new Rectangle(c.Left - S(TileW + 26), c.Top + (c.Height - S(TileH)) / 2, S(TileW), S(TileH)),
            Edge.Right => new Rectangle(c.Right + S(26), c.Top + (c.Height - S(TileH)) / 2, S(TileW), S(TileH)),
            Edge.Top => new Rectangle(c.Left + (c.Width - S(TileW)) / 2, c.Top - S(TileH + 22), S(TileW), S(TileH)),
            _ => new Rectangle(c.Left + (c.Width - S(TileW)) / 2, c.Bottom + S(22), S(TileW), S(TileH)),
        };
    }

    private List<(DeviceTile tile, Rectangle rect)> TileRects()
    {
        var devices = Devices();
        var list = new List<(DeviceTile, Rectangle)>();
        foreach (var (edge, id) in Arrangement)
        {
            var d = devices.FirstOrDefault(t => t.Id == id) ?? new DeviceTile(id, id, DeviceOs.Unknown, false);
            list.Add((d, SlotRect(edge)));
        }
        int x = StripRect.Right - S(12);
        foreach (var d in devices.Where(t => !Arrangement.ContainsValue(t.Id)))
        {
            x -= S(TileW);
            list.Add((d, new Rectangle(x, StripRect.Top + S(34), S(TileW), StripRect.Height - S(44))));
            x -= S(10);
        }
        return list;
    }

    private Edge? NearestSlot(Point p)
    {
        Edge? target = null;
        double best = double.MaxValue;
        foreach (var edge in EdgeExt.All)
        {
            var r = SlotRect(edge);
            var c = new Point(r.Left + r.Width / 2, r.Top + r.Height / 2);
            double dist = Math.Sqrt(Math.Pow(c.X - p.X, 2) + Math.Pow(c.Y - p.Y, 2));
            if (dist < best && dist < S(130)) { best = dist; target = edge; }
        }
        return target;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        HighQuality(g);

        // dotted grid
        using (var dot = new SolidBrush(Color.FromArgb(30, 255, 255, 255)))
            for (int y = S(10); y < StripRect.Top - S(10); y += S(22))
                for (int x = S(10); x < Width; x += S(22))
                    g.FillEllipse(dot, x, y, S(2), S(2));

        Edge? hot = _dragId != null ? NearestSlot(_dragPos) : null;
        foreach (var edge in EdgeExt.All)
        {
            var r = SlotRect(edge);
            // connector line from this PC to the slot
            var c = CenterRect;
            var from = edge switch
            {
                Edge.Left => new Point(c.Left, c.Top + c.Height / 2), Edge.Right => new Point(c.Right, c.Top + c.Height / 2),
                Edge.Top => new Point(c.Left + c.Width / 2, c.Top), _ => new Point(c.Left + c.Width / 2, c.Bottom),
            };
            var to = edge switch
            {
                Edge.Left => new Point(r.Right, r.Top + r.Height / 2), Edge.Right => new Point(r.Left, r.Top + r.Height / 2),
                Edge.Top => new Point(r.Left + r.Width / 2, r.Bottom), _ => new Point(r.Left + r.Width / 2, r.Top),
            };
            bool used = Arrangement.ContainsKey(edge);
            using (var lp = new Pen(used ? WithAlpha(Theme.Accent, 200) : Theme.Border, used ? 2.5f : 1.5f) { DashStyle = used ? DashStyle.Solid : DashStyle.Dot })
                g.DrawLine(lp, from, to);

            if (used && !(hot == edge)) continue;
            using var path = Round(r, S(16));
            using (var fill = new SolidBrush(hot == edge ? WithAlpha(Theme.Accent, 50) : Color.FromArgb(10, 255, 255, 255))) g.FillPath(fill, path);
            using (var dash = new Pen(hot == edge ? Theme.Accent : Theme.Border, hot == edge ? 2f : 1.5f) { DashStyle = DashStyle.Dash }) g.DrawPath(dash, path);
            if (!used)
            {
                DrawIcon(g, GAdd, 11f, new Rectangle(r.Left, r.Top + S(14), r.Width, S(24)), Theme.TextFaint);
                TextRenderer.DrawText(g, edge switch { Edge.Left => "يسار", Edge.Right => "يمين", Edge.Top => "فوق", _ => "تحت" },
                    Theme.Font(9.5f), new Rectangle(r.Left, r.Top + S(40), r.Width, S(26)), Theme.TextFaint,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }

        DrawThisPc(g, CenterRect);

        // strip of unassigned devices
        var sr = StripRect;
        using (var sp = Round(sr, S(16)))
        {
            using (var sb = new SolidBrush(Color.FromArgb(14, 19, 37))) g.FillPath(sb, sp);
            using (var pen = new Pen(Theme.Border) { DashStyle = DashStyle.Dash }) g.DrawPath(pen, sp);
        }
        DrawText(g, "أجهزة مش مترتبة — اسحبها لمكانها حوالين الكمبيوتر", Theme.Font(9.5f, FontStyle.Bold),
            new Rectangle(sr.Left + S(12), sr.Top + S(6), sr.Width - S(24), S(24)), Theme.TextDim);
        var tiles = TileRects();
        if (Devices().Count(t => !Arrangement.ContainsValue(t.Id)) == 0)
            TextRenderer.DrawText(g, Devices().Count == 0
                    ? "لسه مفيش أجهزة — شغّل EdgeHop على الموبايل/اللاب التاني بنفس الكود"
                    : "كل الأجهزة مترتبة ✓ (اسحب أي جهاز هنا عشان تشيله من الترتيب)",
                Theme.Font(9.5f), new Rectangle(sr.Left, sr.Top + S(30), sr.Width, sr.Height - S(30)), Theme.TextFaint,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.RightToLeft);

        foreach (var (tile, rect) in tiles)
        {
            if (tile.Id == _dragId) continue;
            DrawTile(g, tile, rect, false);
        }
        if (_dragId != null && tiles.FirstOrDefault(t => t.tile.Id == _dragId) is { tile: not null } dragged)
        {
            var r = dragged.rect;
            r.Location = new Point(_dragPos.X - _grabOffset.X, _dragPos.Y - _grabOffset.Y);
            DrawTile(g, dragged.tile, r, true);
        }
    }

    private void DrawThisPc(Graphics g, Rectangle c)
    {
        // glow
        for (int i = 4; i >= 1; i--)
        {
            using var gp = Round(RectangleF.Inflate(c, S(i * 5), S(i * 5)), S(20 + i * 5));
            using var gb = new SolidBrush(WithAlpha(Theme.Accent, 10));
            g.FillPath(gb, gp);
        }
        var screen = new RectangleF(c.Left, c.Top, c.Width, c.Height - S(18));
        using (var sp = Round(screen, S(14)))
        {
            using (var sb = new LinearGradientBrush(screen, Theme.Accent, Theme.Accent2, 135f)) g.FillPath(sb, sp);
            using var pen = new Pen(Color.FromArgb(90, Color.White), 1.5f);
            g.DrawPath(pen, sp);
        }
        using (var stand = new SolidBrush(WithAlpha(Theme.Accent, 160)))
        {
            g.FillRectangle(stand, c.Left + c.Width / 2 - S(10), screen.Bottom, S(20), S(10));
            using var bp = Round(new RectangleF(c.Left + c.Width / 2 - S(36), screen.Bottom + S(9), S(72), S(7)), S(3));
            g.FillPath(stand, bp);
        }
        DrawIcon(g, GPc, 20f, new Rectangle(c.Left, c.Top + S(10), c.Width, S(40)), Color.White);
        TextRenderer.DrawText(g, "الكمبيوتر ده", Theme.Font(9f), new Rectangle(c.Left, c.Top + S(48), c.Width, S(20)),
            Color.FromArgb(220, Color.White), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        TextRenderer.DrawText(g, OwnName(), Theme.Font(10.5f, FontStyle.Bold), new Rectangle(c.Left + S(6), c.Top + S(68), c.Width - S(12), S(24)),
            Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }

    private void DrawTile(Graphics g, DeviceTile t, Rectangle r, bool lifted)
    {
        if (lifted)
            using (var sh = Round(new RectangleF(r.X + S(4), r.Y + S(8), r.Width, r.Height), S(16)))
            using (var sb = new SolidBrush(Color.FromArgb(90, 0, 0, 0))) g.FillPath(sb, sh);
        using var path = Round(r, S(16));
        using (var b = new SolidBrush(lifted ? Theme.CardHover : Theme.Card)) g.FillPath(b, path);
        using (var p = new Pen(t.Online ? WithAlpha(Theme.Accent, 200) : Theme.Border, t.Online ? 1.6f : 1f)) g.DrawPath(p, path);

        var badge = new RectangleF(r.Right - S(52), r.Top + (r.Height - S(40)) / 2f, S(40), S(40));
        using (var bp = Round(badge, S(12)))
        {
            if (t.Online) { using var bb = AccentBrush(badge, 45f); g.FillPath(bb, bp); }
            else { using var bb = new SolidBrush(Theme.Border); g.FillPath(bb, bp); }
        }
        DrawIcon(g, t.Os switch { DeviceOs.Android => GPhone, DeviceOs.Windows => GPc, _ => GDevices }, 13f, Rectangle.Round(badge),
            t.Online ? Color.White : Theme.TextDim);
        int tx = r.Left + S(10), tw = (int)badge.Left - S(8) - tx;
        DrawText(g, t.Name, Theme.Font(10f, FontStyle.Bold), new Rectangle(tx, r.Top + r.Height / 2 - S(24), tw, S(24)), Theme.Text);
        DrawText(g, t.Online ? "متصل" : "مش متصل", Theme.Font(9f), new Rectangle(tx, r.Top + r.Height / 2, tw, S(22)),
            t.Online ? Theme.Success : Theme.TextFaint);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        foreach (var (tile, rect) in TileRects())
            if (rect.Contains(e.Location))
            {
                _dragId = tile.Id;
                _dragPos = e.Location;
                _grabOffset = new Point(e.X - rect.X, e.Y - rect.Y);
                Capture = true;
                break;
            }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_dragId == null) { Cursor = TileRects().Any(t => t.rect.Contains(e.Location)) ? Cursors.Hand : Cursors.Default; return; }
        _dragPos = e.Location;
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (_dragId == null) return;
        var id = _dragId;
        _dragId = null;
        Capture = false;

        Edge? target = NearestSlot(e.Location);
        var oldEdge = Arrangement.FirstOrDefault(kv => kv.Value == id).Key;
        bool hadEdge = Arrangement.ContainsValue(id);
        if (hadEdge) Arrangement.Remove(oldEdge);
        if (target is { } t)
        {
            if (Arrangement.TryGetValue(t, out var occupant) && hadEdge) Arrangement[oldEdge] = occupant; // swap
            Arrangement[t] = id;
        }
        Invalidate();
        LayoutEdited?.Invoke();
    }
}
