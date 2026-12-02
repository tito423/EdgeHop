using System.Drawing.Drawing2D;
using EdgeHop.Core;
using EdgeHop.UI;
using static EdgeHop.Native;
using static EdgeHop.UI.Theme;

namespace EdgeHop;

/// <summary>Settings window. Also the hidden message window for the clipboard listener.</summary>
internal sealed class MainForm : Form
{
    private const string SupportUrl = "https://paypal.me/Tito320";

    private readonly AppSettings _cfg;
    private readonly Node _node;
    private readonly Router _router;
    private readonly System.Windows.Forms.Timer _refresh = new() { Interval = 1000 };
    private readonly Dictionary<string, (NavButton nav, Page page)> _pages = new();
    private readonly Panel _content = new() { Dock = DockStyle.Fill, BackColor = Theme.Bg };
    private volatile bool _shown;
    private string _lastClipboardSeen = "";

    // home
    private HeroBanner _hero = null!;
    private DeviceList _devices = null!;
    private ModernButton _scanBtn = null!, _homeBtn = null!, _pauseBtn = null!;
    private Card _warnCard = null!;
    private Lbl _warnText = null!;
    private ModernButton _fwFix = null!;
    // layout
    private readonly LayoutCanvas _canvas = new();
    // settings
    private InputBox _name = null!, _code = null!;
    private Lbl _fp = null!;
    // network
    private InputBox _ip = null!, _log = null!;
    private HBox _manualChips = null!;
    private Lbl _lan = null!, _scanStatus = null!, _fwStatus = null!, _fwThird = null!;
    private ModernButton _scanBtn2 = null!, _fwBtn2 = null!;
    private int _logCount = -1;
    private string _manualKey = "";

    private bool _rulesMissing;
    private List<string> _thirdParty = [];

    public MainForm(AppSettings cfg, Node node, Router router)
    {
        _cfg = cfg;
        _node = node;
        _router = router;
        Theme.Scale = DeviceDpi / 96f;
        Theme.AccentIndex = cfg.Accent;

        Text = "EdgeHop";
        Font = Theme.Font(10f);
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        ClientSize = new Size(S(1120), S(780));
        MinimumSize = new Size(S(900), S(620));
        StartPosition = FormStartPosition.CenterScreen;
        Icon = AppIcon.Create();
        DoubleBuffered = true;

        var sidebar = BuildSidebar();
        Controls.Add(_content);
        Controls.Add(sidebar);

        AddPage("home", "الرئيسية", GHome, BuildHome());
        AddPage("layout", "ترتيب الشاشات", GArrange, BuildLayout());
        AddPage("settings", "الإعدادات", GSettings, BuildSettings());
        AddPage("network", "الاتصال والتشخيص", GNetwork, BuildNetwork());
        Select("home");

        _refresh.Tick += (_, _) => RefreshAll();
        _node.Changed += () => { if (_shown && IsHandleCreated) BeginInvoke(RefreshAll); };
        _router.LayoutChangedByPeer += () => BeginInvoke(() =>
        {
            _canvas.Arrangement = new Dictionary<Edge, string>(_cfg.Layout);
            _canvas.Invalidate();
        });
        _router.ClipboardReceived += text => BeginInvoke(() => SetClipboard(text));
        _router.RemoteChanged += _ => { if (_shown && IsHandleCreated) BeginInvoke(RefreshAll); };
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x02000000; // WS_EX_COMPOSITED: no flicker with the transparent, layered cards
            return cp;
        }
    }

    // =================================================================== shell

    private Control BuildSidebar()
    {
        var side = new Panel { Dock = DockStyle.Right, Width = S(264), BackColor = Theme.Sidebar, Padding = new Padding(S(16), S(18), S(16), S(18)) };
        side.Paint += (_, e) =>
        {
            using var p = new Pen(Theme.Border);
            e.Graphics.DrawLine(p, 0, 0, 0, side.Height);
        };

        var nav = new VBox { Dock = DockStyle.Top, AutoSize = true };
        nav.Controls.Add(new Brand { Height = S(82), Margin = new Padding(0, 0, 0, S(18)) });
        side.Controls.Add(nav);
        side.Tag = nav;

        var bottom = new VBox { Dock = DockStyle.Bottom, AutoSize = true };
        _pauseBtn = new ModernButton("إيقاف مؤقت", GPause, BtnKind.Secondary, TogglePause) { Margin = new Padding(0, 0, 0, S(8)) };
        _homeBtn = new ModernButton("رجّع الماوس هنا", GBack, BtnKind.Ghost, _router.ReturnHome) { Margin = new Padding(0, 0, 0, S(8)) };
        bottom.Controls.Add(_pauseBtn);
        bottom.Controls.Add(_homeBtn);
        bottom.Controls.Add(new Lbl($"الإصدار {Application.ProductVersion.Split('+')[0]}  •  Ctrl+Alt+Home", 8.5f, Theme.TextFaint));
        side.Controls.Add(bottom);
        side.SizeChanged += (_, _) => { nav.Width = bottom.Width = side.ClientSize.Width - side.Padding.Horizontal; };
        return side;
    }

    private void AddPage(string key, string title, string glyph, Page page)
    {
        var nav = new NavButton(title, glyph);
        nav.Click += (_, _) => Select(key);
        var sideNav = (VBox)Controls.OfType<Panel>().First(p => p.Tag is VBox).Tag!;
        sideNav.Controls.Add(nav);
        page.Visible = false;
        _content.Controls.Add(page);
        _pages[key] = (nav, page);
    }

    public void SelectPage(string key) => Select(key);

    private void Select(string key)
    {
        foreach (var (k, (nav, page)) in _pages)
        {
            nav.Selected = k == key;
            page.Visible = k == key;
        }
        RefreshAll();
    }

    private static Page NewPage(string title, string subtitle)
    {
        var page = new Page();
        page.Controls.Add(new Lbl(title, 20f, Theme.Text, FontStyle.Bold) { Margin = new Padding(0, 0, 0, S(2)) });
        page.Controls.Add(new Lbl(subtitle, 10.5f, Theme.TextDim) { Margin = new Padding(0, 0, 0, S(20)) });
        return page;
    }

    // =================================================================== pages

    private Page BuildHome()
    {
        var page = NewPage("أهلًا 👋", "ماوس وكيبورد واحد لكل أجهزتك — حرّك الماوس لآخر الشاشة وهيعدّي للجهاز اللي جنبك.");
        _hero = new HeroBanner();
        page.Controls.Add(_hero);

        _warnCard = new Card("محتاج انتباه", "حاجة ممكن تمنع الأجهزة توصل لبعض", GWarning) { Stroke = Theme.Warning, Visible = false };
        _warnText = new Lbl("", 10f, Theme.Text);
        _fwFix = new ModernButton("اسمح لـ EdgeHop في الجدار الناري", GShield, BtnKind.Primary, FixFirewall);
        _warnCard.Add(_warnText, new HBox(_fwFix, new ModernButton("افتح الاتصال والتشخيص", GNetwork, BtnKind.Secondary, () => Select("network"))));
        page.Controls.Add(_warnCard);

        _scanBtn = new ModernButton("دوّر في الشبكة", GSearch, BtnKind.Primary, () => _ = _node.ScanAsync());
        var devCard = new Card("الأجهزة", "كليك يمين على أي جهاز للخيارات", GDevices);
        _devices = new DeviceList
        {
            EmptyText = "لسه مفيش أجهزة. افتح EdgeHop على الموبايل أو اللاب التاني واكتب نفس كود الاقتران — أو دوس «دوّر في الشبكة».",
        };
        _devices.RowMenu += ShowDeviceMenu;
        _devices.RowClick += row => { if (!row.Online) Select("network"); };
        devCard.Add(_devices, new HBox(_scanBtn,
            new ModernButton("رتّب الأجهزة", GArrange, BtnKind.Secondary, () => Select("layout")),
            new ModernButton("اتصال يدوي بالـ IP", GLink, BtnKind.Secondary, () => { Select("network"); _ip.Box.Focus(); })));
        page.Controls.Add(devCard);

        var tips = new Card("اختصارات مفيدة", "", GKeyboard);
        tips.Add(
            Tip("Ctrl + Alt + Home", "يرجّع الماوس للكمبيوتر ده فورًا من أي جهاز"),
            Tip("Ctrl + Alt + الأسهم", "ينقل الماوس على طول للجهاز اللي في الناحية دي"),
            Tip("Alt + Shift", "وإنت بتتحكم في الموبايل: يبدّل لغة الكتابة اللي بتتبعت"),
            Tip("كليك يمين / زرار الرجوع", "على الموبايل = رجوع، والكليك الوسط = الشاشة الرئيسية"));
        page.Controls.Add(tips);
        return page;
    }

    private static Control Tip(string keys, string what)
    {
        var k = new ModernButton(keys, "", BtnKind.Chip) { Cursor = Cursors.Default, TabStop = false, Font = Theme.Mono(9.5f) };
        k.Size = k.GetPreferredSize(Size.Empty);
        return new HBox(k, new Lbl(what, 10f, Theme.TextDim) { Margin = new Padding(S(8), S(8), 0, 0) });
    }

    private Page BuildLayout()
    {
        var page = NewPage("ترتيب الشاشات", "اسحب كل جهاز وحطّه في الناحية اللي هو فيها فعلًا جنب الكمبيوتر. الطرف التاني بيعرف مكانه لوحده.");
        var card = new Card();
        _canvas.Arrangement = new Dictionary<Edge, string>(_cfg.Layout);
        _canvas.Devices = Tiles;
        _canvas.OwnName = () => _cfg.Name;
        _canvas.LayoutEdited += OnLayoutEdited;
        card.Add(_canvas);
        page.Controls.Add(card);
        page.Controls.Add(new Lbl("💡 تقدر تعمل سلسلة: لاب ← لاب ← موبايل. ولو الموبايل على اليمين، حرّك الماوس لآخر الشاشة يمين وزقّه سنة.", 10f, Theme.TextDim));
        return page;
    }

    private Page BuildSettings()
    {
        var page = NewPage("الإعدادات", "كل حاجة بتتحفظ لوحدها أول ما تغيّرها.");

        // --- identity
        _name = new InputBox("اسم الجهاز", width: 260) { Text = _cfg.Name };
        _code = new InputBox("K7Q4-M2XP-9WRT", mono: true, rtl: false, width: 240) { Text = _cfg.Code };
        _fp = new Lbl("", 9.5f, Theme.TextFaint);
        var id = new Card("الجهاز وكود الاقتران", "لازم نفس الكود يتكتب على كل الأجهزة (لاب أو موبايل)", GKey);
        id.Add(
            new HBox(new Lbl("اسم الجهاز", 10f, Theme.TextDim) { Width = S(110), AutoSize = false, Height = S(40), TextAlign = ContentAlignment.MiddleLeft }, _name),
            new HBox(new Lbl("كود الاقتران", 10f, Theme.TextDim) { Width = S(110), AutoSize = false, Height = S(40), TextAlign = ContentAlignment.MiddleLeft }, _code,
                new ModernButton("", GRefresh, BtnKind.Secondary, () => _code.Text = KeyDerivation.NewCode()),
                new ModernButton("", GCopy, BtnKind.Secondary, () => { try { Clipboard.SetText(_code.Text); } catch { } })),
            _fp,
            new HBox(new ModernButton("حفظ", GSave, BtnKind.Primary, SaveIdentity)));
        page.Controls.Add(id);

        // --- crossing
        var cross = new Card("التنقل بين الأجهزة", "إمتى وإزاي الماوس يعدّي من شاشة للتانية", GMouse);
        cross.Add(
            new ToggleRow("دفعة صغيرة على الحافة", "لازم تزق الماوس سنة زيادة عشان يعدّي — عشان الـ scrollbar ما يرميكش على الجهاز التاني بالغلط", _cfg.EdgePush, v => Set(() => _cfg.EdgePush = v)),
            new ToggleRow("منع التنقل من الأركان", "الماوس ما يعدّيش لو إنت في ركن الشاشة (زرار إغلاق، قايمة ابدأ…)", _cfg.BlockCorners, v => Set(() => _cfg.BlockCorners = v)),
            new ToggleRow("اختصارات Ctrl + Alt + الأسهم", "تنقل الماوس على طول للجهاز اللي في الناحية دي", _cfg.HotkeySwitch, v => Set(() => _cfg.HotkeySwitch = v)),
            Slider("تأخير قبل التنقل", 0, 600, 50, _cfg.SwitchDelayMs, v => v == 0 ? "فوري" : $"{v:0} ms", v => _cfg.SwitchDelayMs = (int)v),
            Slider("سرعة المؤشر لما جهاز تاني بيتحكم هنا", 0.5, 3, 0.1, _cfg.TargetSpeed, v => $"×{v:0.0}", v => _cfg.TargetSpeed = Math.Round(v, 1)));
        page.Controls.Add(cross);

        // --- general
        var general = new Card("عام", "", GSettings);
        var swatches = new Swatches(_cfg.Accent);
        swatches.Selected += i => { Theme.AccentIndex = i; Set(() => _cfg.Accent = i); Invalidate(true); };
        general.Add(
            new ToggleRow("يشتغل مع الويندوز", "بيفتح في الخلفية كمسئول أول ما تدخل على حسابك (من غير رسالة UAC)", _cfg.StartWithWindows, v => Set(() => _cfg.StartWithWindows = v)),
            new ToggleRow("مشاركة الحافظة", "انسخ هنا والصق على الموبايل والعكس", _cfg.ClipboardSync, v => Set(() => _cfg.ClipboardSync = v)),
            new ToggleRow("إشعارات الاتصال", "رسالة صغيرة لما جهاز يتصل أو يفصل", _cfg.Notifications, v => Set(() => _cfg.Notifications = v)),
            new ToggleRow("اسم الجهاز وقت التنقل", "فقاعة صغيرة تحت الشاشة بتقولك الماوس راح فين", _cfg.SwitchToast, v => Set(() => _cfg.SwitchToast = v)),
            new Lbl("لون الواجهة", 10.5f, Theme.Text, FontStyle.Bold) { Margin = new Padding(0, S(12), S(12), S(2)) },
            swatches);
        page.Controls.Add(general);

        var about = new Card("عن التطبيق", "", GInfo);
        about.Add(new HBox(new ModernButton("دعم التطبيق", GLink, BtnKind.Secondary, () => Shell(SupportUrl))));
        page.Controls.Add(about);
        return page;
    }

    private Page BuildNetwork()
    {
        var page = NewPage("الاتصال والتشخيص", "لو الأجهزة مش لاقية بعض، كل اللي محتاجه هنا.");

        // --- scan
        _scanBtn2 = new ModernButton("دوّر في الشبكة دلوقتي", GSearch, BtnKind.Primary, () => _ = _node.ScanAsync());
        _scanStatus = new Lbl("", 10f, Theme.TextDim) { Margin = new Padding(S(8), S(10), 0, 0) };
        _lan = new Lbl("", 10f, Theme.TextDim);
        var scan = new Card("البحث عن الأجهزة", "الكمبيوتر بيتصل بنفسه بكل جهاز في الشبكة — بيشتغل حتى لو برنامج الحماية بيمنع الموبايل يوصل للكمبيوتر", GSearch);
        scan.Add(
            new HBox(_scanBtn2, _scanStatus),
            new ToggleRow("دوّر تلقائي", "كل دقيقة لما مفيش ولا جهاز متصل", _cfg.AutoScan, v => Set(() => { _cfg.AutoScan = v; _node.AutoScan = v; })),
            _lan);
        page.Controls.Add(scan);

        // --- manual
        _ip = new InputBox("192.168.1.20", mono: true, rtl: false, width: 240);
        _ip.Box.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; ConnectManual(); } };
        _manualChips = new HBox();
        var manual = new Card("اتصال يدوي", "اكتب الـ IP اللي ظاهر في تطبيق الموبايل — الكمبيوتر هيفضل يحاول يوصله", GLink);
        manual.Add(new HBox(_ip, new ModernButton("اتصل", GLink, BtnKind.Primary, ConnectManual)), _manualChips);
        page.Controls.Add(manual);

        // --- firewall
        _fwStatus = new Lbl("بيتأكد…", 10f, Theme.Text);
        _fwThird = new Lbl("", 10f, Theme.Warning);
        _fwBtn2 = new ModernButton("ضيف قواعد الجدار الناري تاني", GShield, BtnKind.Secondary, FixFirewall);
        var fw = new Card("الجدار الناري وبرامج الحماية", "", GShield);
        fw.Add(_fwStatus, _fwThird, new HBox(_fwBtn2,
            new ModernButton("إعدادات جدار ويندوز", GSettings, BtnKind.Ghost, () => Shell("firewall.cpl"))));
        page.Controls.Add(fw);

        var tips = new Card("لو لسه مش شغال", "", GInfo);
        tips.Add(
            new Lbl("١. الموبايل والكمبيوتر لازم يكونوا على نفس الواي فاي (مش واحد على الشبكة الرئيسية والتاني على شبكة الضيوف).", 10f, Theme.TextDim),
            new Lbl("٢. نفس كود الاقتران بالظبط على الجهازين — قارن «بصمة الكود» هنا وفي التطبيق.", 10f, Theme.TextDim),
            new Lbl("٣. افتح تطبيق EdgeHop على الموبايل وسيبه مفتوح، وبعدين دوس «دوّر في الشبكة» هنا.", 10f, Theme.TextDim),
            new Lbl("٤. بعض الراوترات فيها «AP Isolation / Client Isolation» بتمنع الأجهزة تشوف بعض — اقفلها من إعدادات الراوتر.", 10f, Theme.TextDim),
            new Lbl("٥. لو عندك Avast أو McAfee أو غيره: ضيف EdgeHop في استثناءات الجدار الناري بتاعه، أو اختار إن شبكة البيت «موثوقة/خاصة».", 10f, Theme.TextDim));
        page.Controls.Add(tips);

        // --- log
        _log = new InputBox("", mono: true, rtl: false, multiline: true, width: 400, height: 280);
        _log.Box.ReadOnly = true;
        var log = new Card("سجل التشخيص", "آخر اللي حصل في الاتصال", GBug);
        log.Add(_log, new HBox(new ModernButton("نسخ السجل", GCopy, BtnKind.Secondary, () =>
        {
            try { Clipboard.SetText(string.Join(Environment.NewLine, _node.LogLines)); } catch { }
        })));
        page.Controls.Add(log);
        return page;
    }

    private SliderRow Slider(string title, double min, double max, double step, double value, Func<double, string> fmt, Action<double> set)
    {
        var s = new SliderRow(title, min, max, step, value, fmt);
        s.Changed += v => set(v);
        s.Committed += _ => Set(() => { });
        return s;
    }

    private void Set(Action change)
    {
        lock (_cfg)
        {
            change();
            _cfg.Save();
        }
    }

    // =================================================================== actions

    private void TogglePause()
    {
        Set(() => _cfg.Paused = !_cfg.Paused);
        if (_cfg.Paused) _router.ReturnHome();
        RefreshAll();
    }

    private void FixFirewall()
    {
        _fwFix.Enabled = _fwBtn2.Enabled = false;
        Task.Run(() =>
        {
            bool ok = Firewall.AddRules();
            BeginInvoke(() =>
            {
                _rulesMissing = !ok;
                _fwFix.Enabled = _fwBtn2.Enabled = true;
                if (!ok) MessageBox.Show(this, "مقدرتش أضيف القاعدة. وافق على رسالة الصلاحيات (UAC) وجرب تاني.", "EdgeHop");
                RefreshAll();
            });
        });
    }

    private static void Shell(string what)
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(what) { UseShellExecute = true }); } catch { }
    }

    private void ShowDeviceMenu(DeviceRow row, Point at)
    {
        var m = DarkMenuRenderer.Menu();
        if (row.Online && _cfg.Layout.ContainsValue(row.Id) && _router.RemoteId != row.Id)
            m.Items.Add("حرّك الماوس للجهاز ده", null, (_, _) => _router.JumpTo(row.Id));
        if (row.Address.Length > 0)
            m.Items.Add("انسخ الـ IP", null, (_, _) => { try { Clipboard.SetText(row.Address); } catch { } });
        if (row.Online)
            m.Items.Add("افصل", null, (_, _) => _node.Disconnect(row.Id));
        m.Items.Add("رتّب الأجهزة…", null, (_, _) => Select("layout"));
        m.Items.Add(new ToolStripSeparator());
        m.Items.Add("انسَ الجهاز ده", null, (_, _) => Forget(row.Id));
        m.Show(at);
    }

    private void Forget(string id)
    {
        var before = new Dictionary<Edge, string>(_cfg.Layout);
        Set(() =>
        {
            foreach (var e in _cfg.Layout.Where(kv => kv.Value == id).Select(kv => kv.Key).ToList()) _cfg.Layout.Remove(e);
            _cfg.KnownNames.Remove(id);
            _cfg.KnownOs.Remove(id);
            _cfg.KnownAddresses.Remove(id);
        });
        _node.KnownAddresses.TryRemove(id, out _);
        _router.PublishLayout(before);
        _node.Disconnect(id);
        _canvas.Arrangement = new Dictionary<Edge, string>(_cfg.Layout);
        RefreshAll();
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
        RefreshAll();
        _canvas.Invalidate();
    }

    private void ConnectManual()
    {
        var text = _ip.Text.Trim();
        if (!Node.TryParseEndpoint(text, out var ep))
        {
            MessageBox.Show(this, "اكتب IP صحيح، مثلًا 192.168.1.20", "EdgeHop");
            return;
        }
        if (!_cfg.ManualPeers.Contains(text)) Set(() => _cfg.ManualPeers.Add(text));
        _node.ManualEndpoints[text] = 0;
        _ = _node.ConnectAsync(ep);
        _ip.Text = "";
        RefreshAll();
    }

    private void RemoveManual(string ep)
    {
        Set(() => _cfg.ManualPeers.Remove(ep));
        _node.ManualEndpoints.TryRemove(ep, out _);
        RefreshAll();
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

    // =================================================================== refresh

    private void RefreshAll()
    {
        if (!IsHandleCreated) return;
        var peers = _node.Peers.ToList();
        var lan = Node.LanAddresses();
        var myIp = lan.FirstOrDefault()?.Address.ToString() ?? "—";

        // ---- hero
        var remote = _node.Get(_router.RemoteId);
        var controller = _node.Get(_router.ControllerId);
        if (_cfg.Paused)
        {
            _hero.State = HeroState.Paused;
            _hero.Title = "EdgeHop متوقف مؤقتًا";
            _hero.Subtitle = "الماوس مش هيعدّي لأي جهاز لحد ما تدوس «تشغيل» من الشريط الجانبي.";
        }
        else if (remote != null)
        {
            _hero.State = HeroState.Connected;
            _hero.Title = $"بتتحكم في {remote.Name}";
            _hero.Subtitle = "حرّك الماوس من نفس الحافة عشان ترجع، أو دوس Ctrl + Alt + Home.";
        }
        else if (controller != null)
        {
            _hero.State = HeroState.Connected;
            _hero.Title = $"{controller.Name} بيتحكم هنا";
            _hero.Subtitle = "ماوس وكيبورد الجهاز التاني شغالين على الكمبيوتر ده دلوقتي.";
        }
        else if (peers.Count > 0)
        {
            _hero.State = HeroState.Connected;
            _hero.Title = peers.Count == 1 ? $"متصل بـ {peers[0].Name}" : $"متصل بـ {peers.Count} أجهزة";
            _hero.Subtitle = _cfg.Layout.Count == 0
                ? "خطوة أخيرة: روح «ترتيب الشاشات» وحط الجهاز في الناحية اللي هو فيها."
                : "جاهز — حرّك الماوس لحافة الشاشة ناحية الجهاز التاني.";
        }
        else if (lan.Count == 0)
        {
            _hero.State = HeroState.Warning;
            _hero.Title = "مش متوصل بشبكة";
            _hero.Subtitle = "وصّل الكمبيوتر بالواي فاي أو بكابل، على نفس الشبكة اللي عليها الموبايل.";
        }
        else
        {
            _hero.State = _node.Scanning ? HeroState.Searching : (_rulesMissing || _thirdParty.Count > 0) && _node.LastError.Length > 0 ? HeroState.Warning : HeroState.Searching;
            _hero.Title = _node.Scanning ? "بيدوّر في الشبكة…" : "بيدوّر على أجهزة…";
            _hero.Subtitle = _node.LastError.Length > 0
                ? "آخر مشكلة: " + _node.LastError
                : "افتح EdgeHop على الموبايل بنفس الكود — هيظهر هنا لوحده.";
        }
        _hero.Chips = [$"IP  {myIp}", $"بصمة الكود  {_node.Fingerprint}"];
        _hero.Invalidate();

        // ---- devices
        var rows = new List<DeviceRow>();
        foreach (var p in peers)
        {
            bool active = _router.RemoteId == p.Id || _router.ControllerId == p.Id;
            string state = _router.RemoteId == p.Id ? "بتتحكم فيه دلوقتي" : _router.ControllerId == p.Id ? "هو اللي بيتحكم هنا" : "متصل";
            rows.Add(new DeviceRow(p.Id, p.Name, p.Os, state, active ? Mix(Theme.Accent2, Color.White, 0.3f) : Theme.Success,
                p.Remote.Address.MapToIPv4().ToString(), Math.Round(p.RttMs), true, active));
        }
        foreach (var s in _node.Seen.Where(s => peers.All(p => p.Id != s.Id)))
        {
            bool same = s.Fingerprint == _node.Fingerprint;
            rows.Add(new DeviceRow(s.Id, s.Name, s.Os, same ? "بيتصل…" : "كود اقتران مختلف — اكتب نفس الكود",
                same ? Theme.Warning : Theme.Danger, s.Endpoint.Address.ToString(), -1, false, false));
        }
        foreach (var id in _cfg.Layout.Values.Concat(_cfg.KnownNames.Keys).Distinct())
        {
            if (rows.Any(r => r.Id == id)) continue;
            rows.Add(new DeviceRow(id, _cfg.KnownNames.GetValueOrDefault(id, id), _cfg.KnownOs.GetValueOrDefault(id), "مش متصل",
                Theme.TextFaint, _cfg.KnownAddresses.GetValueOrDefault(id, ""), -1, false, false));
        }
        _devices.SetRows(rows);

        bool scanning = _node.Scanning;
        foreach (var b in new[] { _scanBtn, _scanBtn2 })
        {
            b.Enabled = !scanning;
            b.Text = scanning ? "بيدوّر…" : b == _scanBtn ? "دوّر في الشبكة" : "دوّر في الشبكة دلوقتي";
        }
        _scanStatus.Text = scanning ? "بيجرّب كل العناوين في الشبكة…" : _node.LastScanResult.Length > 0 ? "آخر نتيجة: " + _node.LastScanResult : "";
        _lan.Text = lan.Count == 0
            ? "⚠ الكمبيوتر مش متوصل بأي شبكة محلية (واي فاي/كابل)."
            : "عناوين الكمبيوتر: " + string.Join("   ", lan.Select(a => $"{a.Address} ({a.Adapter})"));

        // ---- sidebar
        _pauseBtn.Text = _cfg.Paused ? "تشغيل" : "إيقاف مؤقت";
        _pauseBtn.Glyph = _cfg.Paused ? GPlay : GPause;
        _pauseBtn.Kind = _cfg.Paused ? BtnKind.Primary : BtnKind.Secondary;
        _homeBtn.Enabled = _router.RemoteId != null;

        // ---- settings
        _fp.Text = $"بصمة الكود: {_node.Fingerprint}  —  لازم تبقى زي اللي ظاهرة في التطبيق التاني بالظبط";

        // ---- warnings
        var warn = new List<string>();
        if (_rulesMissing) warn.Add("• قاعدة EdgeHop مش موجودة في جدار ويندوز الناري، فالأجهزة التانية مش هتقدر توصل للكمبيوتر.");
        if (_thirdParty.Count > 0)
            warn.Add($"• {string.Join(" و", _thirdParty)} شغال وبيتحكم في الاتصالات بنفسه (مش بيسمع لقواعد ويندوز). لو الموبايل مش بيوصل: ضيف EdgeHop في استثناءات الجدار الناري بتاعه أو خلي شبكة البيت «خاصة/موثوقة». ولحد ما تعمل كده، «دوّر في الشبكة» بيخلي الكمبيوتر هو اللي يتصل بالموبايل.");
        if (lan.Count == 0) warn.Add("• مفيش واي فاي أو كابل شبكة متوصل.");
        bool showWarn = warn.Count > 0 && peers.Count == 0;
        if (_warnCard.Visible != showWarn) _warnCard.Visible = showWarn;
        _warnText.Text = string.Join("\n", warn);
        _fwFix.Visible = _rulesMissing;

        _fwStatus.Text = _rulesMissing ? "✗ قواعد جدار ويندوز الناري ناقصة — دوس الزرار تحت." : "✓ جدار ويندوز الناري: EdgeHop مسموح له (TCP 47801، UDP 47800).";
        _fwStatus.ForeColor = _rulesMissing ? Theme.Danger : Theme.Success;
        _fwThird.Text = _thirdParty.Count == 0 ? "✓ مفيش برنامج حماية تاني بجدار ناري خاص بيه."
            : $"⚠ لقيت جدار ناري تاني: {string.Join("، ", _thirdParty)} — الجدار ده ممكن يمنع الموبايل يوصل حتى لو قاعدة ويندوز موجودة. ضيف EdgeHop.exe (من مجلد التثبيت) في استثناءاته، أو خلي شبكة البيت «خاصة/موثوقة» فيه.";
        _fwThird.ForeColor = _thirdParty.Count == 0 ? Theme.Success : Theme.Warning;

        // ---- manual chips
        var key = string.Join("|", _cfg.ManualPeers);
        if (key != _manualKey)
        {
            _manualKey = key;
            _manualChips.Controls.Clear();
            foreach (var ep in _cfg.ManualPeers.ToList())
            {
                var chip = new ModernButton(ep, GClose, BtnKind.Chip, () => RemoveManual(ep)) { Margin = new Padding(S(8), S(4), 0, S(4)) };
                _manualChips.Controls.Add(chip);
            }
        }

        // ---- log
        var lines = _node.LogLines;
        if (_pages.TryGetValue("network", out var net) && net.page.Visible && (lines.Count != _logCount || (lines.Count > 0 && !_log.Box.Text.EndsWith(lines[^1]))))
        {
            _logCount = lines.Count;
            _log.Box.Text = string.Join(Environment.NewLine, lines.TakeLast(150));
            _log.Box.SelectionStart = _log.Box.TextLength;
            _log.Box.ScrollToCaret();
        }
        _canvas.Invalidate();
    }

    // =================================================================== clipboard

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        DarkTitleBar(Handle);
        AddClipboardFormatListener(Handle);
        Task.Run(() =>
        {
            bool missing = !Firewall.RulesExist();
            var third = Firewall.ThirdPartyFirewalls();
            try
            {
                BeginInvoke(() =>
                {
                    _rulesMissing = missing;
                    _thirdParty = third;
                    RefreshAll();
                });
            }
            catch (InvalidOperationException) { }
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

    // =================================================================== window behaviour

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        _shown = Visible;
        if (Visible) { RefreshAll(); _refresh.Start(); } else _refresh.Stop();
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

    /// <summary>Logo block at the top of the sidebar.</summary>
    private sealed class Brand : Gfx
    {
        public Brand() { Theme.AccentChanged += Invalidate; }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            HighQuality(g);
            var ic = new RectangleF(Width - S(54), S(14), S(52), S(52));
            using (var p = Round(ic, S(16)))
            using (var b = new LinearGradientBrush(ic, Theme.Accent, Theme.Accent2, 45f)) g.FillPath(b, p);
            DrawIcon(g, GMouse, 17f, Rectangle.Round(ic), Color.White);
            DrawText(g, "EdgeHop", Theme.Font(17f, FontStyle.Bold), new Rectangle(0, S(10), Width - S(66), S(34)), Color.White);
            DrawText(g, "ماوس واحد لكل أجهزتك", Theme.Font(9f), new Rectangle(0, S(42), Width - S(66), S(24)), Theme.TextDim);
        }
    }
}
