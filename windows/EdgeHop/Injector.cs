using static EdgeHop.Native;

namespace EdgeHop;

/// <summary>Synthesises local input with SendInput. Every event carries <see cref="Native.InjectionTag"/>.</summary>
internal static unsafe class Injector
{
    private static void Send(INPUT input)
    {
        if (input.type == INPUT_MOUSE) input.u.mi.dwExtraInfo = InjectionTag;
        else input.u.ki.dwExtraInfo = InjectionTag;
        SendInput(1, &input, sizeof(INPUT));
    }

    private static INPUT Mouse(uint flags, int dx = 0, int dy = 0, uint data = 0) =>
        new() { type = INPUT_MOUSE, u = new InputUnion { mi = new MOUSEINPUT { dx = dx, dy = dy, dwFlags = flags, mouseData = data } } };

    /// <summary>Moves the cursor to an exact physical pixel on the virtual desktop.</summary>
    public static void MoveTo(int x, int y)
    {
        var v = VirtualScreen();
        int w = Math.Max(1, v.Right - v.Left), h = Math.Max(1, v.Bottom - v.Top);
        // Aim at the pixel centre so rounding inside Windows lands exactly on (x, y).
        int nx = (int)(((long)(x - v.Left) * 65536 + 32768) / w);
        int ny = (int)(((long)(y - v.Top) * 65536 + 32768) / h);
        Send(Mouse(MOUSEEVENTF_MOVE | MOUSEEVENTF_ABSOLUTE | MOUSEEVENTF_VIRTUALDESK, nx, ny));
    }

    public static void Button(int button, bool down)
    {
        switch (button)
        {
            case 1: Send(Mouse(down ? MOUSEEVENTF_LEFTDOWN : MOUSEEVENTF_LEFTUP)); break;
            case 2: Send(Mouse(down ? MOUSEEVENTF_RIGHTDOWN : MOUSEEVENTF_RIGHTUP)); break;
            case 3: Send(Mouse(down ? MOUSEEVENTF_MIDDLEDOWN : MOUSEEVENTF_MIDDLEUP)); break;
            case 4: Send(Mouse(down ? MOUSEEVENTF_XDOWN : MOUSEEVENTF_XUP, data: 1)); break;
            case 5: Send(Mouse(down ? MOUSEEVENTF_XDOWN : MOUSEEVENTF_XUP, data: 2)); break;
        }
    }

    public static void Wheel(int vertical, int horizontal)
    {
        if (vertical != 0) Send(Mouse(MOUSEEVENTF_WHEEL, data: unchecked((uint)vertical)));
        if (horizontal != 0) Send(Mouse(MOUSEEVENTF_HWHEEL, data: unchecked((uint)horizontal)));
    }

    private static bool IsExtendedVk(int vk) => vk is
        0x21 or 0x22 or 0x23 or 0x24 or 0x25 or 0x26 or 0x27 or 0x28 // PgUp PgDn End Home arrows
        or 0x2D or 0x2E // Insert Delete
        or 0x5B or 0x5C or 0x5D // Win keys, Apps
        or 0x6F or 0x90 // numpad divide, NumLock
        or 0xA3 or 0xA5; // right Ctrl, right Alt

    public static void Key(int vk, int scan, bool up, bool extended)
    {
        if (scan == 0)
        {
            scan = (int)MapVirtualKey((uint)vk, 0);
            extended |= IsExtendedVk(vk);
        }
        uint flags = (up ? KEYEVENTF_KEYUP : 0) | (extended ? KEYEVENTF_EXTENDEDKEY : 0);
        Send(new INPUT { type = INPUT_KEYBOARD, u = new InputUnion { ki = new KEYBDINPUT { wVk = (ushort)vk, wScan = (ushort)scan, dwFlags = flags } } });
    }

    /// <summary>Types arbitrary Unicode text, independent of the local keyboard layout.</summary>
    public static void Text(string text)
    {
        foreach (var ch in text)
        {
            if (ch == '\n') { Key(0x0D, 0, false, false); Key(0x0D, 0, true, false); continue; }
            if (ch == '\r') continue;
            foreach (var up in new[] { false, true })
                Send(new INPUT
                {
                    type = INPUT_KEYBOARD,
                    u = new InputUnion { ki = new KEYBDINPUT { wScan = ch, dwFlags = KEYEVENTF_UNICODE | (up ? KEYEVENTF_KEYUP : 0) } },
                });
        }
    }
}
