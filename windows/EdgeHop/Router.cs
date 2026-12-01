using EdgeHop.Core;
using static EdgeHop.Native;

namespace EdgeHop;

/// <summary>
/// The brain: decides when the pointer leaves this PC, streams local input to the current
/// target, and plays back input from a remote controller. See docs/PROTOCOL.md.
/// </summary>
internal sealed class Router
{
    private const int VK_HOME = 0x24, VK_LSHIFT = 0xA0, VK_RSHIFT = 0xA1, VK_LMENU = 0xA4, VK_RMENU = 0xA5;

    private readonly Node _node;
    private readonly AppSettings _cfg;
    private readonly KeyTranslator _keys = new();
    private readonly object _gate = new();

    // ---- controller side (our mouse drives someone else)
    private string? _remoteId;
    private POINT _park;
    private readonly bool[] _passKeyUp = new bool[256];
    private int _localButtons;
    private Edge _pushEdge = Edge.None;
    private int _pushCount;

    // ---- target side (someone else drives us)
    private string? _controllerId;
    private Edge _entryEdge = Edge.None;
    private string _entryNeighbor = "";
    private readonly HashSet<int> _heldKeys = new();
    private readonly HashSet<int> _heldButtons = new();

    public Router(Node node, AppSettings cfg)
    {
        _node = node;
        _cfg = cfg;
    }

    /// <summary>Raised (from any thread) when control moves. Arg = remote device id or null.</summary>
    public event Action<string?>? RemoteChanged;
    public event Action<string>? ClipboardReceived;
    public event Action? LayoutChangedByPeer;

    public string? RemoteId => _remoteId;
    public string? ControllerId => _controllerId;

    // =====================================================================
    // Local hooks (hook thread)
    // =====================================================================

    public bool OnMouse(int msg, in MSLLHOOKSTRUCT h)
    {
        lock (_gate)
        {
            if (_remoteId == null)
            {
                switch (msg)
                {
                    case WM_LBUTTONDOWN or WM_RBUTTONDOWN or WM_MBUTTONDOWN or WM_XBUTTONDOWN: _localButtons++; break;
                    case WM_LBUTTONUP or WM_RBUTTONUP or WM_MBUTTONUP or WM_XBUTTONUP: _localButtons = Math.Max(0, _localButtons - 1); break;
                    case WM_MOUSEMOVE when _localButtons == 0: return TryCross(h.pt);
                }
                return false;
            }

            var link = _node.Get(_remoteId);
            if (link == null) { ExitRemote(Edge.None, 0, sendRelease: false); return false; }

            switch (msg)
            {
                case WM_MOUSEMOVE:
                    int dx = h.pt.X - _park.X, dy = h.pt.Y - _park.Y;
                    if (dx != 0 || dy != 0) link.Send(Msg.Move(dx, dy));
                    if (Diag.Enabled) Diag.Log($"move {dx},{dy} pt={h.pt.X},{h.pt.Y}");
                    break;
                case WM_LBUTTONDOWN: link.Send(Msg.Button(1, true)); break;
                case WM_LBUTTONUP: link.Send(Msg.Button(1, false)); break;
                case WM_RBUTTONDOWN: link.Send(Msg.Button(2, true)); break;
                case WM_RBUTTONUP: link.Send(Msg.Button(2, false)); break;
                case WM_MBUTTONDOWN: link.Send(Msg.Button(3, true)); break;
                case WM_MBUTTONUP: link.Send(Msg.Button(3, false)); break;
                case WM_XBUTTONDOWN or WM_XBUTTONUP:
                    link.Send(Msg.Button((h.mouseData >> 16) == 1 ? 4 : 5, msg == WM_XBUTTONDOWN));
                    break;
                case WM_MOUSEWHEEL: link.Send(Msg.Wheel((short)(h.mouseData >> 16), 0)); break;
                case WM_MOUSEHWHEEL: link.Send(Msg.Wheel(0, (short)(h.mouseData >> 16))); break;
            }
            return true; // swallow: the local PC must not react
        }
    }

    public bool OnKey(int msg, in KBDLLHOOKSTRUCT h)
    {
        lock (_gate)
        {
            if (_remoteId == null) return false;
            var link = _node.Get(_remoteId);
            if (link == null) { ExitRemote(Edge.None, 0, sendRelease: false); return false; }

            int vk = (int)(h.vkCode & 0xFF);
            bool up = (h.flags & LLKHF_UP) != 0;

            // Keys already held when the pointer left keep their key-up locally (no stuck Ctrl).
            if (_passKeyUp[vk])
            {
                if (up) { _passKeyUp[vk] = false; return false; }
                return true; // auto-repeat of a key held across the switch: drop it
            }

            _keys.Update(vk, up);

            if (!up && vk == VK_HOME && _keys.Ctrl && _keys.Alt)
            {
                ExitRemote(Edge.None, 0, sendRelease: true); // emergency / manual return
                return true;
            }
            if (!up && ((vk is VK_LSHIFT or VK_RSHIFT && _keys.Alt) || (vk is VK_LMENU or VK_RMENU && _keys.Shift)))
                _keys.NextLayout();

            var text = _keys.Translate(vk, (int)h.scanCode, up);
            link.Send(Msg.Key(vk, (int)h.scanCode, up, (h.flags & LLKHF_EXTENDED) != 0, _keys.Mods, text));
            return true;
        }
    }

    private bool TryCross(POINT pt)
    {
        var edge = Screens.EdgeAt(pt);
        if (edge == Edge.None) { _pushEdge = Edge.None; _pushCount = 0; return false; }
        if (!_cfg.Layout.TryGetValue(edge, out var id)) return false;
        var link = _node.Get(id);
        if (link == null) return false;
        if (_cfg.BlockCorners && Screens.NearCorner(pt, edge)) return false;
        if (_cfg.EdgePush)
        {
            // Require one extra "push" against the edge so hitting a scrollbar does not switch.
            if (_pushEdge != edge) { _pushEdge = edge; _pushCount = 1; return false; }
            if (++_pushCount < 2) return false;
        }
        _pushEdge = Edge.None;
        _pushCount = 0;
        EnterRemote(link, edge.Opposite(), Screens.PosOnEdge(pt, edge), _node.Id);
        return true;
    }

    private void EnterRemote(PeerLink link, Edge edgeOnTarget, int pos, string neighborId)
    {
        // The pointer is leaving: if we were being driven by someone, that ends now.
        if (_controllerId != null) { ReleaseHeld(); _controllerId = null; }

        for (int vk = 7; vk < 256; vk++) _passKeyUp[vk] = (GetAsyncKeyState(vk) & 0x8000) != 0;
        GetCursorPos(out var cur);
        _park = Screens.Center(cur);
        SetCursorPos(_park.X, _park.Y);
        _keys.Begin();
        _remoteId = link.Id;
        Diag.Log($"enter remote {link.Name} edge={edgeOnTarget} pos={pos} park={_park.X},{_park.Y}");
        link.Send(Msg.Enter(edgeOnTarget, pos, neighborId));
        RemoteChanged?.Invoke(_remoteId);
    }

    private void ExitRemote(Edge edgeHere, int pos, bool sendRelease)
    {
        var old = _remoteId;
        if (old == null) return;
        Diag.Log($"exit remote ({old}) at {edgeHere} pos={pos}");
        _remoteId = null;
        if (sendRelease) _node.Get(old)?.Send(Msg.Release());
        var p = edgeHere == Edge.None ? _park : Screens.PointOnEdge(edgeHere, pos, 3);
        SetCursorPos(p.X, p.Y);
        Array.Clear(_passKeyUp);
        _pushEdge = Edge.None;
        _pushCount = 0;
        RemoteChanged?.Invoke(null);
    }

    /// <summary>Take the pointer back (hotkey, tray menu, peer lost).</summary>
    public void ReturnHome()
    {
        lock (_gate) ExitRemote(Edge.None, 0, sendRelease: true);
    }

    public void OnPeerDisconnected(PeerLink link)
    {
        lock (_gate)
        {
            if (_remoteId == link.Id) ExitRemote(Edge.None, 0, sendRelease: false);
            if (_controllerId == link.Id) { ReleaseHeld(); _controllerId = null; }
        }
    }

    // =====================================================================
    // Network (link reader threads)
    // =====================================================================

    public void OnMessage(PeerLink link, Msg m)
    {
        if (Diag.Enabled && m.Type != MsgType.Move) Diag.Log($"<- {link.Name}: {m}");
        switch (m.Type)
        {
            case MsgType.Clipboard:
                ClipboardReceived?.Invoke(m.S);
                return;
            case MsgType.LayoutHint:
                ApplyLayoutHint(link, m.EdgeValue, m.B == 1);
                return;
        }

        lock (_gate)
        {
            switch (m.Type)
            {
                case MsgType.Enter:
                    if (_remoteId != null) ExitRemote(Edge.None, 0, sendRelease: true);
                    if (_controllerId != null && _controllerId != link.Id) ReleaseHeld();
                    _controllerId = link.Id;
                    _entryEdge = m.EdgeValue;
                    _entryNeighbor = m.S;
                    if (_entryEdge != Edge.None)
                    {
                        var p = Screens.PointOnEdge(_entryEdge, m.B, 1);
                        Injector.MoveTo(p.X, p.Y);
                    }
                    break;

                case MsgType.Release:
                    if (_controllerId == link.Id) { ReleaseHeld(); _controllerId = null; }
                    break;

                case MsgType.Move:
                    if (_controllerId == link.Id) TargetMove(link, m.A, m.B);
                    break;

                case MsgType.Button:
                    if (_controllerId != link.Id) break;
                    bool down = m.B == 1;
                    if (down) _heldButtons.Add(m.A); else _heldButtons.Remove(m.A);
                    Injector.Button(m.A, down);
                    break;

                case MsgType.Wheel:
                    if (_controllerId == link.Id) Injector.Wheel(m.A, m.B);
                    break;

                case MsgType.Key:
                    if (_controllerId != link.Id) break;
                    if (m.A != 0)
                    {
                        if (m.KeyUp) _heldKeys.Remove(m.A); else _heldKeys.Add(m.A);
                        Injector.Key(m.A, m.B, m.KeyUp, m.KeyExtended);
                    }
                    else if (!m.KeyUp && m.S.Length > 0)
                    {
                        Injector.Text(m.S);
                    }
                    break;

                case MsgType.Leave:
                    if (_remoteId != link.Id) break;
                    if (m.S == _node.Id)
                    {
                        ExitRemote(m.EdgeValue, m.B, sendRelease: false);
                    }
                    else if (_node.Get(m.S) is { } next)
                    {
                        _remoteId = next.Id;
                        next.Send(Msg.Enter(m.EdgeValue, m.B, link.Id));
                        RemoteChanged?.Invoke(_remoteId);
                    }
                    else
                    {
                        ExitRemote(Edge.None, 0, sendRelease: false);
                    }
                    break;
            }
        }
    }

    private void TargetMove(PeerLink link, int dx, int dy)
    {
        GetCursorPos(out var cur);
        int nx = cur.X + dx, ny = cur.Y + dy;
        if (!OnAnyMonitor(nx, ny))
        {
            var exit = Screens.ExitEdge(cur, nx, ny);
            if (exit != Edge.None && _heldButtons.Count == 0)
            {
                string? dest = _cfg.Layout.TryGetValue(exit, out var d) ? d
                    : exit == _entryEdge && _entryNeighbor.Length > 0 ? _entryNeighbor : null;
                if (dest != null && !(_cfg.BlockCorners && Screens.NearCorner(cur, exit)))
                {
                    int pos = Screens.PosOnEdge(cur, exit);
                    ReleaseHeld();
                    _controllerId = null;
                    link.Send(Msg.Leave(dest, exit.Opposite(), pos));
                    return;
                }
            }
            var r = MonitorRect(cur);
            nx = Math.Clamp(nx, r.Left, r.Right - 1);
            ny = Math.Clamp(ny, r.Top, r.Bottom - 1);
        }
        Injector.MoveTo(nx, ny);
    }

    private void ReleaseHeld()
    {
        foreach (var vk in _heldKeys) Injector.Key(vk, 0, true, false);
        foreach (var b in _heldButtons) Injector.Button(b, false);
        _heldKeys.Clear();
        _heldButtons.Clear();
    }

    // =====================================================================
    // Layout sharing
    // =====================================================================

    private void ApplyLayoutHint(PeerLink link, Edge edge, bool set)
    {
        if (edge == Edge.None) return;
        lock (_cfg)
        {
            if (set)
            {
                if (_cfg.Layout.ContainsKey(edge) || _cfg.Layout.ContainsValue(link.Id)) return;
                _cfg.Layout[edge] = link.Id;
            }
            else
            {
                if (!_cfg.Layout.TryGetValue(edge, out var cur) || cur != link.Id) return;
                _cfg.Layout.Remove(edge);
            }
            _cfg.Save();
        }
        LayoutChangedByPeer?.Invoke();
    }

    /// <summary>Tell neighbours where we are on their screen so they need no setup.</summary>
    public void PublishLayout(Dictionary<Edge, string>? before = null)
    {
        if (before != null)
            foreach (var (edge, id) in before)
                if (!_cfg.Layout.TryGetValue(edge, out var now) || now != id)
                    _node.Get(id)?.Send(Msg.LayoutHint(edge.Opposite(), false));
        foreach (var (edge, id) in _cfg.Layout)
            _node.Get(id)?.Send(Msg.LayoutHint(edge.Opposite(), true));
    }
}
