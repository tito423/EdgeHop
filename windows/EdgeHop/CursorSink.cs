using static EdgeHop.Native;

namespace EdgeHop;

/// <summary>
/// A tiny, nearly invisible, non-activating window parked under the cursor while another
/// device is being controlled. Its class cursor is blank, so the local arrow disappears.
/// </summary>
internal sealed class CursorSink : Form
{
    private static readonly nint BlankCursor = CreateCursor(0, 0, 0, 32, 32,
        Enumerable.Repeat((byte)0xFF, 128).ToArray(), new byte[128]);

    public CursorSink()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Size = new Size(48, 48);
        Opacity = 0.01;
        TopMost = true;
        BackColor = Color.Black;
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x80 /*TOOLWINDOW*/ | 0x08000000 /*NOACTIVATE*/ | 0x8 /*TOPMOST*/;
            return cp;
        }
    }

    public void ShowAt(POINT p)
    {
        Location = new Point(p.X - Width / 2, p.Y - Height / 2);
        if (!Visible) Show();
        SetCursorPos(p.X, p.Y); // forces WM_SETCURSOR on this window
        SetCursor(BlankCursor);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_SETCURSOR)
        {
            SetCursor(BlankCursor);
            m.Result = 1;
            return;
        }
        base.WndProc(ref m);
    }
}
