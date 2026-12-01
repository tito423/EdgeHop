using EdgeHop.Core;
using static EdgeHop.Native;

namespace EdgeHop;

/// <summary>
/// While keys are swallowed for a remote device, Windows no longer tracks their state, so we
/// keep our own modifier state and translate keys to text with the user's active layout.
/// </summary>
internal sealed class KeyTranslator
{
    private const int VK_SHIFT = 0x10, VK_CONTROL = 0x11, VK_MENU = 0x12, VK_CAPITAL = 0x14,
        VK_LSHIFT = 0xA0, VK_RSHIFT = 0xA1, VK_LCONTROL = 0xA2, VK_RCONTROL = 0xA3, VK_LMENU = 0xA4, VK_RMENU = 0xA5,
        VK_LWIN = 0x5B, VK_RWIN = 0x5C;

    private readonly byte[] _state = new byte[256];
    private readonly char[] _buf = new char[8];
    private nint _hkl;
    private bool _caps;

    public void Begin()
    {
        Array.Clear(_state);
        var fg = GetForegroundWindow();
        _hkl = GetKeyboardLayout(GetWindowThreadProcessId(fg, out _));
        if (_hkl == 0) _hkl = GetKeyboardLayout(0);
        _caps = (GetKeyState(VK_CAPITAL) & 1) != 0;
    }

    public bool Shift => (_state[VK_SHIFT] & 0x80) != 0;
    public bool Ctrl => (_state[VK_CONTROL] & 0x80) != 0;
    public bool Alt => (_state[VK_MENU] & 0x80) != 0;
    public bool Win => (_state[VK_LWIN] & 0x80) != 0 || (_state[VK_RWIN] & 0x80) != 0;

    public KeyMods Mods =>
        (Shift ? KeyMods.Shift : 0) | (Ctrl ? KeyMods.Ctrl : 0) | (Alt ? KeyMods.Alt : 0) |
        (Win ? KeyMods.Win : 0) | (_caps ? KeyMods.Caps : 0);

    public void Update(int vk, bool up)
    {
        if (vk is < 0 or > 255) return;
        _state[vk] = up ? (byte)0 : (byte)0x80;
        _state[VK_SHIFT] = (byte)((_state[VK_LSHIFT] | _state[VK_RSHIFT] | (vk == VK_SHIFT ? _state[vk] : 0)) & 0x80);
        _state[VK_CONTROL] = (byte)((_state[VK_LCONTROL] | _state[VK_RCONTROL] | (vk == VK_CONTROL ? _state[vk] : 0)) & 0x80);
        _state[VK_MENU] = (byte)((_state[VK_LMENU] | _state[VK_RMENU] | (vk == VK_MENU ? _state[vk] : 0)) & 0x80);
        if (vk == VK_CAPITAL && !up) _caps = !_caps;
    }

    /// <summary>Alt+Shift while controlling a remote device: cycle the layout we translate with.</summary>
    public void NextLayout()
    {
        int n = GetKeyboardLayoutList(0, null);
        if (n <= 1) return;
        var list = new nint[n];
        GetKeyboardLayoutList(n, list);
        int i = Array.IndexOf(list, _hkl);
        _hkl = list[(i + 1) % n];
    }

    /// <summary>The text this key-down produces, or "" for shortcuts and non-printing keys.</summary>
    public string Translate(int vk, int scan, bool up)
    {
        if (up || Win) return "";
        bool altGr = Ctrl && Alt;
        if ((Ctrl || Alt) && !altGr) return "";
        _state[VK_CAPITAL] = (byte)(_caps ? 1 : 0);
        // flag 0x4: do not change the kernel keyboard state (keeps dead keys of other apps intact)
        int n = ToUnicodeEx((uint)vk, (uint)scan, _state, _buf, _buf.Length, 0x4, _hkl);
        if (n <= 0) return "";
        var s = new string(_buf, 0, n);
        foreach (var c in s) if (c < 0x20 || c == 0x7F) return "";
        return s;
    }
}
