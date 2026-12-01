using EdgeHop.Core;
using static EdgeHop.Native;

namespace EdgeHop;

/// <summary>Edge geometry over the whole (multi-monitor) desktop, in physical pixels.</summary>
internal static class Screens
{
    /// <summary>The outer desktop edge the point is touching, or None.</summary>
    public static Edge EdgeAt(POINT p)
    {
        var r = MonitorRect(p);
        if (p.X >= r.Right - 1 && !OnAnyMonitor(r.Right, p.Y)) return Edge.Right;
        if (p.X <= r.Left && !OnAnyMonitor(r.Left - 1, p.Y)) return Edge.Left;
        if (p.Y <= r.Top && !OnAnyMonitor(p.X, r.Top - 1)) return Edge.Top;
        if (p.Y >= r.Bottom - 1 && !OnAnyMonitor(p.X, r.Bottom)) return Edge.Bottom;
        return Edge.None;
    }

    /// <summary>Which edge of <paramref name="from"/>'s monitor a move to (nx, ny) leaves through.</summary>
    public static Edge ExitEdge(POINT from, int nx, int ny)
    {
        if (OnAnyMonitor(nx, ny)) return Edge.None;
        var r = MonitorRect(from);
        int overRight = nx - (r.Right - 1), overLeft = r.Left - nx, overBottom = ny - (r.Bottom - 1), overTop = r.Top - ny;
        int best = 0;
        var edge = Edge.None;
        if (overRight > best) { best = overRight; edge = Edge.Right; }
        if (overLeft > best) { best = overLeft; edge = Edge.Left; }
        if (overBottom > best) { best = overBottom; edge = Edge.Bottom; }
        if (overTop > best) { edge = Edge.Top; }
        return edge;
    }

    /// <summary>Position along the edge, 0..65535, relative to the whole desktop.</summary>
    public static int PosOnEdge(POINT p, Edge e)
    {
        var v = VirtualScreen();
        return e is Edge.Left or Edge.Right
            ? Scale(p.Y - v.Top, v.Bottom - v.Top)
            : Scale(p.X - v.Left, v.Right - v.Left);
    }

    private static int Scale(int offset, int length) =>
        Math.Clamp((int)((long)offset * 65535 / Math.Max(1, length - 1)), 0, 65535);

    /// <summary>A point just inside the given desktop edge at the given position.</summary>
    public static POINT PointOnEdge(Edge e, int pos, int inset)
    {
        var v = VirtualScreen();
        int w = v.Right - v.Left, h = v.Bottom - v.Top;
        int along = e is Edge.Left or Edge.Right
            ? v.Top + (int)((long)pos * (h - 1) / 65535)
            : v.Left + (int)((long)pos * (w - 1) / 65535);
        var probe = e switch
        {
            Edge.Left => new POINT(v.Left, along),
            Edge.Right => new POINT(v.Right - 1, along),
            Edge.Top => new POINT(along, v.Top),
            Edge.Bottom => new POINT(along, v.Bottom - 1),
            _ => Center(),
        };
        if (e == Edge.None) return probe;
        var r = MonitorRect(probe);
        int x = Math.Clamp(probe.X, r.Left, r.Right - 1), y = Math.Clamp(probe.Y, r.Top, r.Bottom - 1);
        return e switch
        {
            Edge.Left => new POINT(r.Left + inset, y),
            Edge.Right => new POINT(r.Right - 1 - inset, y),
            Edge.Top => new POINT(x, r.Top + inset),
            _ => new POINT(x, r.Bottom - 1 - inset),
        };
    }

    /// <summary>True when the point is close to a corner along the given edge (avoids accidental switches).</summary>
    public static bool NearCorner(POINT p, Edge e)
    {
        var r = MonitorRect(p);
        if (e is Edge.Left or Edge.Right)
        {
            int m = Math.Max(16, (r.Bottom - r.Top) / 30);
            return p.Y - r.Top < m || r.Bottom - 1 - p.Y < m;
        }
        int mx = Math.Max(16, (r.Right - r.Left) / 30);
        return p.X - r.Left < mx || r.Right - 1 - p.X < mx;
    }

    public static POINT Center(POINT? near = null)
    {
        var r = MonitorRect(near ?? new POINT(0, 0), near == null ? MONITOR_DEFAULTTOPRIMARY : MONITOR_DEFAULTTONEAREST);
        return new POINT((r.Left + r.Right) / 2, (r.Top + r.Bottom) / 2);
    }

    public static (int w, int h) PrimarySize()
    {
        var r = MonitorRect(new POINT(0, 0), MONITOR_DEFAULTTOPRIMARY);
        return (r.Right - r.Left, r.Bottom - r.Top);
    }
}
