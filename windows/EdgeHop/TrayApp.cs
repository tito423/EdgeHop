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
    private readonly UI.SwitchToast _toast = new();
    private readonly NotifyIcon _tray;
    private readonly Icon _idleIcon = AppIcon.Create();
    private readonly Icon _activeIcon = AppIcon.Create(active: true);

    public TrayApp(bool minimized)
    {
        using (var g = Graphics.FromHwnd(0)) UI.Theme.Scale = g.DpiX / 96f;
        UI.Theme.AccentIndex = _cfg.Accent;
        _node = new Node(_cfg.Id, _cfg.Name, DeviceOs.Windows, _cfg.Code, Screens.PrimarySize) { AutoScan = _cfg.AutoScan };
        foreach (var ep in _cfg.ManualPeers) _node.ManualEndpoints[ep] = 0;
        foreach (var (id, addr) in _cfg.KnownAddresses) _node.KnownAddresses[id] = addr;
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
                _cfg.KnownAddresses[link.Id] = link.Remote.Address.MapToIPv4().ToString();
                _cfg.Save();
            }
            Notify($"{link.Name} اتصل", "تقدر تحرّك الماوس للجهاز ده دلوقتي.");
        };
        _node.PeerDisconnected += (link, reason) =>
        {
            _router.OnPeerDisconnected(link);
            if (reason is not ("shutdown" or "pairing code changed" or "replaced")) Notify($"{link.Name} اتفصل", "هيحاول يرجع يتصل لوحده.");
        };
        _router.RemoteChanged += OnRemoteChanged;
        _router.Crossed += name =>
        {
            if (_cfg.SwitchToast) _form.BeginInvoke(() => _toast.Flash(name, name == _cfg.Name));
        };

        var menu = UI.DarkMenuRenderer.Menu();
        menu.Items.Add("الإعدادات والأجهزة", null, (_, _) => ShowSettings());
        menu.Items.Add("رجّع الماوس للجهاز ده (Ctrl+Alt+Home)", null, (_, _) => _router.ReturnHome());
        var pause = new ToolStripMenuItem("إيقاف مؤقت") { CheckOnClick = true, Checked = _cfg.Paused };
        pause.Click += (_, _) =>
        {
            lock (_cfg) { _cfg.Paused = pause.Checked; _cfg.Save(); }
            if (_cfg.Paused) _router.ReturnHome();
        };
        menu.Opening += (_, _) => pause.Checked = _cfg.Paused;
        menu.Items.Add(pause);
        menu.Items.Add("دوّر في الشبكة", null, (_, _) => _ = _node.ScanAsync());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("خروج", null, (_, _) => ExitThread());
        _tray = new NotifyIcon { Icon = _idleIcon, Text = "EdgeHop", Visible = true, ContextMenuStrip = menu };
        _tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) ShowSettings(); };

        _hooks = new Hooks(_router.OnMouse, _router.OnKey);
        try
        {
            _node.Start();
        }
        catch (Exception e) when (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("EDGEHOP_SNAPSHOT")))
        {
            _ = e; // snapshot mode next to a running copy: ports are taken, the UI still renders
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
            var pages = new Queue<string>(["home", "layout", "settings", "network"]);
            t.Tick += (_, _) =>
            {
                if (pages.Count == 0) { t.Stop(); ExitThread(); return; }
                var page = pages.Dequeue();
                _form.SelectPage(page);
                Application.DoEvents();
                using var bmp = new Bitmap(_form.Width, _form.Height);
                _form.DrawToBitmap(bmp, new Rectangle(Point.Empty, _form.Size));
                bmp.Save(snapshot.Replace(".png", "-" + page + ".png"), System.Drawing.Imaging.ImageFormat.Png);
            };
            t.Interval = 1200;
            t.Start();
            return;
        }

        if (!minimized || _cfg.IsFirstRun) ShowSettings();
        else _tray.ShowBalloonTip(2000, "EdgeHop", "شغال في الخلفية — دوس على الأيقونة للإعدادات.", ToolTipIcon.Info);
    }

    private void Notify(string title, string text)
    {
        if (!_cfg.Notifications) return;
        try { _form.BeginInvoke(() => _tray.ShowBalloonTip(2500, title, text, ToolTipIcon.None)); } catch { }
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
                var tooltip = "EdgeHop → " + name;
                const int maxTooltipLength = 63;
                if (tooltip.Length > maxTooltipLength)
                {
                    // Do not split a surrogate pair at the tray tooltip limit.
                    int length = char.IsHighSurrogate(tooltip[maxTooltipLength - 1])
                        ? maxTooltipLength - 1
                        : maxTooltipLength;
                    tooltip = tooltip[..length];
                }
                _tray.Text = tooltip;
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
