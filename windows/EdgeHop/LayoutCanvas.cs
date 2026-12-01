using System.Drawing.Drawing2D;
using EdgeHop.Core;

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

    private string? _dragId;
    private Point _dragPos;
    private Point _grabOffset;

    public LayoutCanvas()
    {
        DoubleBuffered = true;
        RightToLeft = RightToLeft.No; // keep left = left
        Font = new Font("Segoe UI", 9f);
        MinimumSize = new Size(520, 300);
    }

    public Func<string> OwnName = () => Environment.MachineName;

    private float S => DeviceDpi / 96f;
    private int P(float v) => (int)(v * S);

    private Rectangle CenterRect => new(Width / 2 - P(75), P(80), P(150), P(90));
    private Rectangle StripRect => new(P(8), P(80 + 90 + 10 + 65 + 14), Width - P(16), P(62));

    private Rectangle SlotRect(Edge e)
    {
        var c = CenterRect;
        return e switch
        {
            Edge.Left => new Rectangle(c.Left - P(160), c.Top + P(10), P(150), P(70)),
            Edge.Right => new Rectangle(c.Right + P(10), c.Top + P(10), P(150), P(70)),
            Edge.Top => new Rectangle(c.Left, c.Top - P(75), P(150), P(65)),
            _ => new Rectangle(c.Left, c.Bottom + P(10), P(150), P(65)),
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
        int x = StripRect.Left + P(8);
        foreach (var d in devices.Where(t => !Arrangement.ContainsValue(t.Id)))
        {
            list.Add((d, new Rectangle(x, StripRect.Top + P(8), P(130), StripRect.Height - P(16))));
            x += P(138);
        }
        return list;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.FromArgb(246, 247, 250));

        using var dash = new Pen(Color.FromArgb(180, 186, 200), 1.5f * S) { DashStyle = DashStyle.Dash };
        foreach (var edge in EdgeExt.All)
            if (!Arrangement.ContainsKey(edge))
            {
                var r = SlotRect(edge);
                g.DrawRectangle(dash, r);
                TextRenderer.DrawText(g, edge switch
                {
                    Edge.Left => "يسار", Edge.Right => "يمين", Edge.Top => "فوق", _ => "تحت",
                }, Font, r, Color.FromArgb(150, 155, 170), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }

        DrawBox(g, CenterRect, "هذا الجهاز\n" + OwnName(), Color.FromArgb(37, 99, 235), Color.White);

        using (var strip = new SolidBrush(Color.FromArgb(232, 235, 241))) g.FillRectangle(strip, StripRect);
        if (Devices().Count == 0)
            TextRenderer.DrawText(g, "لا توجد أجهزة بعد — شغّل EdgeHop على الموبايل/اللاب التاني بنفس الكود",
                Font, StripRect, Color.Gray, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

        foreach (var (tile, rect) in TileRects())
        {
            if (tile.Id == _dragId) continue;
            DrawTile(g, tile, rect);
        }
        if (_dragId != null && TileRects().FirstOrDefault(t => t.tile.Id == _dragId) is { tile: not null } dragged)
        {
            var r = dragged.rect;
            r.Location = new Point(_dragPos.X - _grabOffset.X, _dragPos.Y - _grabOffset.Y);
            DrawTile(g, dragged.tile, r);
        }
    }

    private void DrawTile(Graphics g, DeviceTile t, Rectangle r)
    {
        var icon = t.Os switch { DeviceOs.Android => "📱", DeviceOs.Windows => "💻", _ => "❔" };
        var bg = t.Online ? Color.White : Color.FromArgb(240, 240, 240);
        DrawBox(g, r, $"{icon}  {t.Name}\n{(t.Online ? "متصل" : "غير متصل")}", bg, t.Online ? Color.FromArgb(20, 20, 30) : Color.Gray);
        using var dot = new SolidBrush(t.Online ? Color.FromArgb(22, 163, 74) : Color.FromArgb(180, 180, 180));
        g.FillEllipse(dot, r.Right - P(14), r.Top + P(6), P(8), P(8));
    }

    private void DrawBox(Graphics g, Rectangle r, string text, Color bg, Color fg)
    {
        using var path = Rounded(r, P(10));
        using var b = new SolidBrush(bg);
        using var p = new Pen(Color.FromArgb(200, 205, 215));
        g.FillPath(b, path);
        g.DrawPath(p, path);
        TextRenderer.DrawText(g, text, Font, r, fg,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
    }

    private static GraphicsPath Rounded(Rectangle r, int radius)
    {
        var path = new GraphicsPath();
        int d = radius * 2;
        path.AddArc(r.Left, r.Top, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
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

        Edge? target = null;
        double best = double.MaxValue;
        foreach (var edge in EdgeExt.All)
        {
            var r = SlotRect(edge);
            var c = new Point(r.Left + r.Width / 2, r.Top + r.Height / 2);
            double dist = Math.Sqrt(Math.Pow(c.X - e.X, 2) + Math.Pow(c.Y - e.Y, 2));
            if (dist < best && dist < P(110)) { best = dist; target = edge; }
        }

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
