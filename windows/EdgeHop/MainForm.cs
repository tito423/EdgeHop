using EdgeHop.Core;
using static EdgeHop.Native;

namespace EdgeHop;

/// <summary>Settings window. Also the hidden message window for the clipboard listener.</summary>
internal sealed class MainForm : Form
{
    private readonly AppSettings _cfg;
    private readonly Node _node;
    private readonly Router _router;
    private readonly LayoutCanvas _canvas = new() { Dock = DockStyle.Fill };
    private readonly ListView _list = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HeaderStyle = ColumnHeaderStyle.Nonclickable };
    private readonly TextBox _name = new() { Width = 200 };
    private readonly TextBox _code = new() { Width = 170, Font = new Font("Consolas", 11f) };
    private readonly Label _fp = new() { AutoSize = true, ForeColor = Color.Gray, Padding = new Padding(0, 7, 0, 0) };
    private readonly TextBox _ip = new() { Width = 170, PlaceholderText = "192.168.1.20" };
    private readonly Label _status = new() { AutoSize = true, ForeColor = Color.FromArgb(37, 99, 235), Padding = new Padding(0, 6, 0, 0) };
    private readonly System.Windows.Forms.Timer _refresh = new() { Interval = 1000 };
    private readonly Button _firewall = new()
    {
        Text = "🛡 اسمح لـ EdgeHop في الجدار الناري (مطلوب مرة واحدة)", AutoSize = true, Visible = false,
        BackColor = Color.FromArgb(255, 247, 237),
    };
    private volatile bool _shown;

    private string _lastClipboardSeen = "";

    public MainForm(AppSettings cfg, Node node, Router router)
    {
        _cfg = cfg;
        _node = node;
        _router = router;

        Text = "EdgeHop — ماوس وكيبورد واحد لكل أجهزتك";
        RightToLeft = RightToLeft.Yes;
        Font = new Font("Segoe UI", 9.5f);
        float s = DeviceDpi / 96f;
        ClientSize = new Size((int)(800 * s), (int)(840 * s));
        MinimumSize = new Size((int)(720 * s), (int)(720 * s));
        StartPosition = FormStartPosition.CenterScreen;
        Icon = AppIcon.Create();

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding((int)(12 * s)) };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 365 * s));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Controls.Add(root);

        // --- identity
        var save = new Button { Text = "حفظ", AutoSize = true };
        var gen = new Button { Text = "كود جديد", AutoSize = true };
        var copy = new Button { Text = "نسخ", AutoSize = true };
        save.Click += (_, _) => SaveIdentity();
        gen.Click += (_, _) => { _code.Text = KeyDerivation.NewCode(); };
        copy.Click += (_, _) => Clipboard.SetText(_code.Text);
        root.Controls.Add(Row(Lbl("اسم الجهاز:"), _name, Lbl("كود الاقتران:"), _code, gen, copy, save));
        root.Controls.Add(Row(Lbl("نفس الكود لازم يتكتب على كل الأجهزة (لاب أو موبايل)."), _fp));

        // --- layout
        var group = new GroupBox { Text = "ترتيب الأجهزة — اسحب كل جهاز للجنب اللي هو فيه فعلًا", Dock = DockStyle.Fill, Padding = new Padding(8) };
        group.Controls.Add(_canvas);
        root.Controls.Add(group);
        _canvas.Arrangement = new Dictionary<Edge, string>(_cfg.Layout);
        _canvas.Devices = Tiles;
        _canvas.OwnName = () => _cfg.Name;
        _canvas.LayoutEdited += OnLayoutEdited;

        // --- devices
        root.Controls.Add(Row(Lbl("الأجهزة:"), _status));
        _list.Columns.Add("الجهاز", 200);
        _list.Columns.Add("النظام", 90);
        _list.Columns.Add("الحالة", 170);
        _list.Columns.Add("العنوان", 140);
        _list.Columns.Add("زمن الاستجابة", 110);
        root.Controls.Add(_list);

        var connect = new Button { Text = "اتصال يدوي بالـ IP", AutoSize = true };
        connect.Click += (_, _) => ConnectManual();
        _firewall.Click += (_, _) =>
        {
            _firewall.Enabled = false;
            bool ok = Firewall.AddRules();
            _firewall.Visible = !ok;
            _firewall.Enabled = true;
            if (!ok) MessageBox.Show(this, "مقدرتش أضيف القاعدة. وافق على رسالة الصلاحيات (UAC) وجرب تاني.", "EdgeHop");
        };
        root.Controls.Add(Row(Lbl("لو الأجهزة مش ظاهرة تلقائي:"), _ip, connect, _firewall));

        // --- options
        var autostart = Check("يشتغل مع الويندوز", _cfg.StartWithWindows, v => _cfg.StartWithWindows = v);
        var corners = Check("منع التنقل من الأركان", _cfg.BlockCorners, v => _cfg.BlockCorners = v);
        var push = Check("دفعة صغيرة على الحافة قبل التنقل", _cfg.EdgePush, v => _cfg.EdgePush = v);
        var clip = Check("مشاركة الحافظة (نسخ/لصق)", _cfg.ClipboardSync, v => _cfg.ClipboardSync = v);
        var hint = new Label { AutoSize = true, ForeColor = Color.Gray, Text = "Ctrl + Alt + Home يرجّع الماوس للجهاز ده فورًا", Padding = new Padding(0, 6, 0, 0) };
        root.Controls.Add(Row(autostart, corners, push, clip));
        root.Controls.Add(Row(hint));

        _name.Text = _cfg.Name;
        _code.Text = _cfg.Code;
        _fp.Text = "بصمة الكود: " + _node.Fingerprint;

        _refresh.Tick += (_, _) => RefreshDevices();
        _node.Changed += () => { if (_shown && IsHandleCreated) BeginInvoke(RefreshDevices); };
        _router.LayoutChangedByPeer += () => BeginInvoke(() =>
        {
            _canvas.Arrangement = new Dictionary<Edge, string>(_cfg.Layout);
            _canvas.Invalidate();
        });
        _router.ClipboardReceived += text => BeginInvoke(() => SetClipboard(text));
    }

    // ------------------------------------------------------------------ helpers

    private static Label Lbl(string text) => new() { Text = text, AutoSize = true, Padding = new Padding(0, 7, 0, 0) };

    private static FlowLayoutPanel Row(params Control[] controls)
    {
        var p = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true, FlowDirection = FlowDirection.RightToLeft };
        p.Controls.AddRange(controls);
        return p;
    }

    private CheckBox Check(string text, bool value, Action<bool> set)
    {
        var c = new CheckBox { Text = text, Checked = value, AutoSize = true };
        c.CheckedChanged += (_, _) => { set(c.Checked); _cfg.Save(); };
        return c;
    }

    private IReadOnlyList<DeviceTile> Tiles()
    {
        var tiles = new Dictionary<string, DeviceTile>();
        foreach (var s in _node.Seen) tiles[s.Id] = new DeviceTile(s.Id, s.Name, s.Os, false);
        foreach (var p in _node.Peers) tiles[p.Id] = new DeviceTile(p.Id, p.Name, p.Os, true);
        foreach (var id in _cfg.Layout.Values)
            if (!tiles.ContainsKey(id))
                tiles[id] = new DeviceTile(id, _cfg.KnownNames.GetValueOrDefault(id, id), _cfg.KnownOs.GetValueOrDefault(id), false);
        return tiles.Values.Where(t => _node.Get(t.Id) != null || _cfg.Layout.ContainsValue(t.Id) ||
                                       _node.Seen.Any(s => s.Id == t.Id && s.Fingerprint == _node.Fingerprint)).ToList();
    }

    private void SaveIdentity()
    {
        var code = _code.Text.Trim();
        if (KeyDerivation.Normalize(code).Length < 6)
        {
            MessageBox.Show(this, "الكود لازم يكون 6 حروف/أرقام على الأقل.", "EdgeHop");
            return;
        }
        _cfg.Name = string.IsNullOrWhiteSpace(_name.Text) ? Environment.MachineName : _name.Text.Trim();
        _node.Name = _cfg.Name;
        if (_cfg.Code != code)
        {
            _cfg.Code = code;
            Cursor = Cursors.WaitCursor;
            _node.SetCode(code);
            Cursor = Cursors.Default;
        }
        _cfg.Save();
        _fp.Text = "بصمة الكود: " + _node.Fingerprint;
    }

    private void ConnectManual()
    {
        var text = _ip.Text.Trim();
        if (!Node.TryParseEndpoint(text, out var ep))
        {
            MessageBox.Show(this, "اكتب IP صحيح، مثلًا 192.168.1.20", "EdgeHop");
            return;
        }
        if (!_cfg.ManualPeers.Contains(text)) { _cfg.ManualPeers.Add(text); _cfg.Save(); }
        _node.ManualEndpoints[text] = 0;
        _ = _node.ConnectAsync(ep);
        _status.Text = "بيحاول يتصل بـ " + ep + " …";
    }

    private void OnLayoutEdited()
    {
        var before = new Dictionary<Edge, string>(_cfg.Layout);
        lock (_cfg)
        {
            _cfg.Layout = new Dictionary<Edge, string>(_canvas.Arrangement);
            _cfg.Save();
        }
        _router.PublishLayout(before);
    }

    private void RefreshDevices()
    {
        _list.BeginUpdate();
        _list.Items.Clear();
        var shown = new HashSet<string>();
        foreach (var p in _node.Peers)
        {
            shown.Add(p.Id);
            string state = _router.RemoteId == p.Id ? "🖱 بتتحكم فيه دلوقتي"
                : _router.ControllerId == p.Id ? "🖱 هو اللي بيتحكم هنا" : "✅ متصل";
            _list.Items.Add(new ListViewItem([p.Name, OsName(p.Os), state, p.Remote.Address.MapToIPv4().ToString(),
                p.RttMs < 0 ? "—" : $"{p.RttMs:0.0} ms"]));
        }
        foreach (var s in _node.Seen.Where(s => !shown.Contains(s.Id)))
        {
            string state = s.Fingerprint == _node.Fingerprint ? "⏳ بيتصل…" : "⚠ كود اقتران مختلف";
            _list.Items.Add(new ListViewItem([s.Name, OsName(s.Os), state, s.Endpoint.Address.ToString(), "—"]));
        }
        _list.EndUpdate();

        _status.Text = _node.Peers.Count == 0
            ? (string.IsNullOrEmpty(_node.LastError) ? "بيدوّر على أجهزة في نفس الشبكة…" : "آخر خطأ: " + _node.LastError)
            : $"{_node.Peers.Count} جهاز متصل";
        _canvas.Invalidate();
    }

    private static string OsName(DeviceOs os) => os switch { DeviceOs.Android => "Android", DeviceOs.Windows => "Windows", _ => "?" };

    // ------------------------------------------------------------------ clipboard

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        AddClipboardFormatListener(Handle);
        Task.Run(() =>
        {
            bool missing = !Firewall.RulesExist();
            try { BeginInvoke(() => _firewall.Visible = missing); } catch (InvalidOperationException) { }
        });
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        RemoveClipboardFormatListener(Handle);
        base.OnHandleDestroyed(e);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_CLIPBOARDUPDATE) OnClipboardChanged();
        base.WndProc(ref m);
    }

    private void OnClipboardChanged()
    {
        if (!_cfg.ClipboardSync) return;
        try
        {
            if (!Clipboard.ContainsText()) return;
            var text = Clipboard.GetText();
            if (text.Length == 0 || text.Length > 1_000_000 || text == _lastClipboardSeen) return;
            _lastClipboardSeen = text;
            _node.Broadcast(Msg.Clipboard(text));
        }
        catch { /* clipboard busy */ }
    }

    private void SetClipboard(string text)
    {
        if (!_cfg.ClipboardSync || text == _lastClipboardSeen) return;
        _lastClipboardSeen = text;
        for (int i = 0; i < 5; i++)
        {
            try { Clipboard.SetText(text); return; }
            catch { Thread.Sleep(30); }
        }
    }

    // ------------------------------------------------------------------ window behaviour

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        _shown = Visible;
        if (Visible) { RefreshDevices(); _refresh.Start(); } else _refresh.Stop();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true; // keep running in the tray
            Hide();
            return;
        }
        base.OnFormClosing(e);
    }
}
