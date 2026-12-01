using System.Diagnostics;
using static EdgeHop.Native;

namespace EdgeHop;

/// <summary>
/// Low-level mouse and keyboard hooks on their own high-priority thread with a bare message
/// loop. The callbacks must return fast (Windows silently drops slow LL hooks), so they only
/// do arithmetic and enqueue network messages.
/// </summary>
internal sealed unsafe class Hooks : IDisposable
{
    public delegate bool MouseHandler(int msg, in MSLLHOOKSTRUCT h);
    public delegate bool KeyHandler(int msg, in KBDLLHOOKSTRUCT h);

    private readonly MouseHandler _onMouse;
    private readonly KeyHandler _onKey;
    private readonly HookProc _mouseProc;
    private readonly HookProc _keyProc;
    private uint _threadId;
    private nint _mouseHook, _keyHook;

    public Hooks(MouseHandler onMouse, KeyHandler onKey)
    {
        _onMouse = onMouse;
        _onKey = onKey;
        _mouseProc = MouseProc; // keep delegates alive for the lifetime of the hooks
        _keyProc = KeyProc;
    }

    public void Start()
    {
        using var ready = new ManualResetEventSlim();
        var t = new Thread(() =>
        {
            _threadId = GetCurrentThreadId();
            var mod = GetModuleHandle(null);
            _mouseHook = SetWindowsHookEx(WH_MOUSE_LL, _mouseProc, mod, 0);
            _keyHook = SetWindowsHookEx(WH_KEYBOARD_LL, _keyProc, mod, 0);
            ready.Set();
            while (GetMessage(out _, 0, 0, 0) > 0) { }
            UnhookWindowsHookEx(_mouseHook);
            UnhookWindowsHookEx(_keyHook);
        })
        { IsBackground = true, Name = "EdgeHop hooks", Priority = ThreadPriority.Highest };
        t.Start();
        ready.Wait(3000);
        if (_mouseHook == 0 || _keyHook == 0) throw new InvalidOperationException("Could not install input hooks.");
    }

    private nint MouseProc(int code, nint wParam, nint lParam)
    {
        if (code >= 0)
        {
            ref var h = ref *(MSLLHOOKSTRUCT*)lParam;
            if (EdgeHop.Core.Diag.Enabled && wParam != WM_MOUSEMOVE) EdgeHop.Core.Diag.Log($"hook mouse msg={wParam:X} flags={h.flags} extra={h.dwExtraInfo}");
            if (h.dwExtraInfo != InjectionTag)
            {
                try { if (_onMouse((int)wParam, in h)) return 1; }
                catch (Exception e) { Trace.WriteLine(e); }
            }
        }
        return CallNextHookEx(0, code, wParam, lParam);
    }

    private nint KeyProc(int code, nint wParam, nint lParam)
    {
        if (code >= 0)
        {
            ref var h = ref *(KBDLLHOOKSTRUCT*)lParam;
            if (h.dwExtraInfo != InjectionTag)
            {
                try { if (_onKey((int)wParam, in h)) return 1; }
                catch (Exception e) { Trace.WriteLine(e); }
            }
        }
        return CallNextHookEx(0, code, wParam, lParam);
    }

    public void Dispose()
    {
        if (_threadId != 0) PostThreadMessage(_threadId, 0x0012 /* WM_QUIT */, 0, 0);
    }
}
