using System.Drawing.Drawing2D;
using EdgeHop.Core;

namespace EdgeHop;

internal static class AppIcon
{
    /// <summary>Two screens joined by an arrow, drawn at runtime (no binary assets needed).</summary>
    public static Icon Create(bool active = false)
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var blue = active ? Color.FromArgb(22, 163, 74) : Color.FromArgb(37, 99, 235);
            using var b = new SolidBrush(blue);
            using var w = new Pen(Color.White, 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.FillRectangle(b, 1, 6, 15, 20);
            g.FillRectangle(b, 19, 9, 11, 17);
            g.DrawLine(w, 6, 16, 25, 16);
            g.DrawLine(w, 20, 11, 25, 16);
            g.DrawLine(w, 20, 21, 25, 16);
        }
        return Icon.FromHandle(bmp.GetHicon());
    }
}

/// <summary>Owns everything: settings, network node, router, hooks and the tray icon.</summary>
internal sealed class TrayApp : ApplicationContext
{
    private readonly AppSettings _cfg = AppSettings.Load();
    private readonly Node _node;
    private readonly Router _router;
    private readonly Hooks _hooks;
    private readonly MainForm _form;
    private readonly CursorSink _sink = new();
    private readonly NotifyIcon _tray;
    private readonly Icon _idleIcon = AppIcon.Create();
    private readonly Icon _activeIcon = AppIcon.Create(active: true);

    public TrayApp(bool minimized)
    {
        _node = new Node(_cfg.Id, _cfg.Name, DeviceOs.Windows, _cfg.Code, Screens.PrimarySize);
        foreach (var ep in _cfg.ManualPeers) _node.ManualEndpoints[ep] = 0;
        _router = new Router(_node, _cfg);
        _form = new MainForm(_cfg, _node, _router);
        _ = _form.Handle; // create the window so it can marshal calls and listen to the clipboard
        _ = _sink.Handle;

        _node.MessageReceived += _router.OnMessage;
        _node.PeerConnected += link =>
        {
            _router.PublishLayout();
            lock (_cfg)
            {
                _cfg.KnownNames[link.Id] = link.Name;
                _cfg.KnownOs[link.Id] = link.Os;
                _cfg.Save();
            }
        };
        _node.PeerDisconnected += (link, _) => _router.OnPeerDisconnected(link);
        _router.RemoteChanged += OnRemoteChanged;

        var menu = new ContextMenuStrip { RightToLeft = RightToLeft.Yes };
        menu.Items.Add("الإعدادات والأجهزة", null, (_, _) => ShowSettings());
        menu.Items.Add("رجّع الماوس للجهاز ده (Ctrl+Alt+Home)", null, (_, _) => _router.ReturnHome());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("خروج", null, (_, _) => ExitThread());
        _tray = new NotifyIcon { Icon = _idleIcon, Text = "EdgeHop", Visible = true, ContextMenuStrip = menu };
        _tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) ShowSettings(); };

        _hooks = new Hooks(_router.OnMouse, _router.OnKey);
        try
        {
            _node.Start();
        }
        catch (Exception e)
        {
            MessageBox.Show("EdgeHop could not open its network ports (47800/47801). Is it already running?\n\n" + e.Message, "EdgeHop");
        }
        _hooks.Start();

        var snapshot = Environment.GetEnvironmentVariable("EDGEHOP_SNAPSHOT");
        if (!string.IsNullOrEmpty(snapshot))
        {
            // Developer aid: render the settings window to a PNG and quit (used for README screenshots).
            _form.StartPosition = FormStartPosition.Manual;
            _form.Location = new Point(-4000, -4000);
            _form.Show();
            var t = new System.Windows.Forms.Timer { Interval = 2500 };
            t.Tick += (_, _) =>
            {
                t.Stop();
                using var bmp = new Bitmap(_form.Width, _form.Height);
                _form.DrawToBitmap(bmp, new Rectangle(Point.Empty, _form.Size));
                bmp.Save(snapshot, System.Drawing.Imaging.ImageFormat.Png);
                ExitThread();
            };
            t.Start();
            return;
        }

        if (!minimized || _cfg.IsFirstRun) ShowSettings();
        else _tray.ShowBalloonTip(2000, "EdgeHop", "شغال في الخلفية — دوس على الأيقونة للإعدادات.", ToolTipIcon.Info);
    }

    public void ShowSettings()
    {
        _form.Show();
        if (_form.WindowState == FormWindowState.Minimized) _form.WindowState = FormWindowState.Normal;
        _form.Activate();
    }

    private void OnRemoteChanged(string? remoteId)
    {
        _form.BeginInvoke(() =>
        {
            if (remoteId == null)
            {
                _sink.Hide();
                _tray.Icon = _idleIcon;
                _tray.Text = "EdgeHop";
            }
            else
            {
                Native.GetCursorPos(out var p);
                _sink.ShowAt(p);
                _tray.Icon = _activeIcon;
                var name = _node.Get(remoteId)?.Name ?? "?";
                _tray.Text = ("EdgeHop → " + name)[..Math.Min(63, 11 + name.Length)];
            }
        });
    }

    protected override void ExitThreadCore()
    {
        _router.ReturnHome();
        _hooks.Dispose();
        _node.Dispose();
        _tray.Visible = false;
        _tray.Dispose();
        base.ExitThreadCore();
    }
}
