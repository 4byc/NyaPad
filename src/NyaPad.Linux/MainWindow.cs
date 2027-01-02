using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using NyaPad.Core;
using NyaPad.Linux.Devices;
using Path = Avalonia.Controls.Shapes.Path;

namespace NyaPad.Linux;

sealed class MainWindow : Window
{
    static readonly (string Page, string Icon)[] Menu =
    [
        ("Home", "M4,11 L12,4 L20,11 M6,10 L6,20 L18,20 L18,10 M10,20 L10,14 L14,14 L14,20"),
        ("Buttons", "M12,3 A3,3 0 1 0 12,9 A3,3 0 1 0 12,3 M6,9 A3,3 0 1 0 6,15 A3,3 0 1 0 6,9 M18,9 A3,3 0 1 0 18,15 A3,3 0 1 0 18,9 M12,15 A3,3 0 1 0 12,21 A3,3 0 1 0 12,15"),
        ("Sticks", "M12,3 A9,9 0 1 0 12,21 A9,9 0 1 0 12,3 M14,7 A3,3 0 1 0 14,13 A3,3 0 1 0 14,7"),
        ("Settings", "M4,7 L20,7 M4,12 L20,12 M4,17 L20,17 M9,5 L9,9 M15,10 L15,14 M8,15 L8,19"),
    ];

    readonly Host host;
    readonly DispatcherTimer timer;
    EngineStatus status = new(EngineState.Starting);
    Action<EngineStatus> show = _ => { };
    string page = "Home";
    string? note; // the answer to the last permission question
    bool asking;
    Tap[] nav = [];
    StackPanel content = new();
    ScrollViewer scroll = new();

    public MainWindow(Host host)
    {
        this.host = host;
        (Title, Width, Height, MinWidth, MinHeight) = ("NyaPad", 1060, 660, 860, 560);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        using (var icon = typeof(MainWindow).Assembly.GetManifestResourceStream("nyapad.png")!) Icon = new WindowIcon(new Bitmap(icon));
        Draw();
        timer = new DispatcherTimer(TimeSpan.FromMilliseconds(33), DispatcherPriority.Background, (_, _) => { if (WindowState != WindowState.Minimized) Show(host.Engine.Status); });
        var save = new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Background, (_, _) => host.Keeper.Flush());
        Activated += (_, _) => Motion.Awake = true;
        Deactivated += (_, _) => Motion.Awake = false;
        Closed += (_, _) => { timer.Stop(); save.Stop(); };
        KeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape || page == "Home") return;
            Open("Home");
            e.Handled = true;
        };
        timer.Stop();
    }

    public void Start() => timer.Start();

    public void Show(EngineStatus next)
    {
        if (ReferenceEquals(next, status)) return;
        var other = next.State != status.State || next.Problem != status.Problem;
        status = next;
        if (other && page == "Home") Open("Home", enter: false); // it has other parts then
        else show(next);
    }

    static string PageName(string page) => page switch
    {
        "Home" => L.T("Home", "Beranda"),
        "Buttons" => L.T("Buttons", "Tombol"),
        "Sticks" => L.T("Sticks and rumble", "Stik dan getaran"),
        _ => L.T("Settings", "Pengaturan"),
    };

    /// <summary>Everything again, for another theme or language.</summary>
    public void Draw()
    {
        (Background, Foreground) = (Look.P.Bg, Look.P.Text);
        nav = [.. Menu.Select(m => new Tap(Ui.Across(12, Sign(m.Icon), Ui.T(PageName(m.Page), 14, wrap: false)), PageName(m.Page), () => Open(m.Page), corner: 19, padding: new Thickness(12, 11)) { Tag = m.Page })];
        var nya = Ui.Nya(Mood.Happy, 34);
        var brand = Ui.Across(10, nya, Ui.Stack(0, Ui.T("NyaPad", 17, bold: true, wrap: false), Ui.T(L.T("for Linux", "untuk Linux"), 11.5, Look.P.Muted, wrap: false)));
        brand.Margin = new Thickness(6, 2, 0, 16);
        DockPanel.SetDock(brand, Dock.Top);
        DockPanel.SetDock(nav[^1], Dock.Bottom);
        var side = new Border
        {
            Width = 212, Margin = new Thickness(12, 12, 0, 12), CornerRadius = new CornerRadius(26), Background = Look.P.SideBg, BorderBrush = Look.P.CardBorder, BorderThickness = new Thickness(1),
            Child = new DockPanel { Margin = new Thickness(10, 12), Children = { brand, nav[^1], Ui.Stack(4, [.. nav[..^1]]) } },
        };
        DockPanel.SetDock(side, Dock.Left);
        content = new StackPanel { Spacing = 14, Margin = new Thickness(18, 14, 20, 16) };
        scroll = new ScrollViewer { Content = content, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        Content = new DockPanel { Children = { side, scroll } };
        Open(page, enter: false);
    }

    static Path Sign(string shape) => new()
    {
        Data = Geometry.Parse(shape), Width = 20, Height = 20, Stretch = Stretch.Uniform, Stroke = Look.P.Accent, StrokeThickness = 1.8,
        StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round, VerticalAlignment = VerticalAlignment.Center,
    };

    public void Open(string next) => Open(next, enter: next != page);

    void Open(string next, bool enter)
    {
        page = next;
        foreach (var n in nav) n.Background = (string?)n.Tag == page ? Look.P.NavSelected : Brushes.Transparent;
        show = _ => { };
        Control[] parts = page switch { "Home" => Home(), "Buttons" => Buttons(), "Sticks" => Sticks(), _ => Settings() };
        content.Children.Clear();
        content.Children.AddRange(parts);
        show(status);
        if (!enter) return;
        scroll.Offset = default;
        Motion.Enter(parts);
    }

    // ---------------- Home ----------------

    Control[] Home()
    {
        var (title, detail) = (Ui.T("", 22, bold: true), Ui.T("", 13.5, Look.P.Muted));
        AutomationProperties.SetLiveSetting(title, AutomationLiveSetting.Polite);
        var face = new Border { Width = 78, Height = 78 };
        Mood? mood = null;
        Motion.Alive(face, t => face.RenderTransform = new TranslateTransform(0, Math.Sin(t * 1.6) * 2.5));
        var hero = Ui.Card(Ui.Line(face, Ui.Stack(4, title, detail), null, 18));

        void Head(EngineStatus s)
        {
            (title.Text, detail.Text) = (Texts.Headline(s), Texts.Detail(s));
            if (NyaMood.For(s) is var now && now == mood) return;
            mood = now;
            face.Child = Ui.Nya(now, 78);
        }

        if (status.State == EngineState.DriverMissing)
        {
            show = Head;
            return [hero, GivePermission()];
        }

        var pad = new PadView { Height = 330 };
        var (battery, delay) = (Ui.T("", 20, bold: true, wrap: false), Ui.T("", 20, bold: true, wrap: false));
        var charge = Ui.T("", 12, Look.P.Muted);
        var shake = Ui.Ghost(L.T("Test rumble", "Tes getaran"), () => host.Engine.TestRumble());
        var side = Ui.Stack(12,
            Tile(L.T("Battery", "Baterai"), battery, charge),
            Tile(L.T("Delay in NyaPad", "Jeda di NyaPad"), delay, Ui.T(L.T("average of the last second", "rata-rata detik terakhir"), 12, Look.P.Muted)),
            Tile(L.T("Games see", "Terbaca di game"), Ui.T("Xbox 360", 20, bold: true, wrap: false), Ui.T(L.T("instead of the real one", "bukan controller aslinya"), 12, Look.P.Muted)),
            shake);
        (shake.HorizontalAlignment, shake.HorizontalContentAlignment) = (HorizontalAlignment.Stretch, HorizontalAlignment.Center);
        side.Width = 220;
        var main = Ui.Line(null, Ui.Card(pad), side, 14);
        show = s =>
        {
            Head(s);
            pad.Show(s.Input, s.Pad);
            pad.Opacity = s.Pad == null ? 0.45 : 1;
            battery.Text = s.Battery is { } b ? $"{b}%" : "–";
            charge.Text = s.Pad == null ? L.T("no controller", "belum ada controller") : s.Charging ? L.T("charging", "sedang dicas") : s.Battery == null ? L.T("Linux doesn't tell", "Linux tidak memberi tahu") : L.T("in use", "sedang dipakai");
            delay.Text = s.Pad == null ? "–" : L.T(FormattableString.Invariant($"{s.DelayMs:0.0} ms"), $"{s.DelayMs:0.0} ms");
            (shake.IsEnabled, shake.Opacity) = (s.Pad != null, s.Pad != null ? 1 : 0.5);
        };
        List<Control> all = [hero, main];
        if (host.FileProblem is { } problem) all.Add(Warning(problem, null));
        if (status.State == EngineState.Failed) all.Insert(1, Warning(status.Error ?? "", Ui.Primary(L.T("Try again", "Coba lagi"), host.Engine.Start)));
        return [.. all];
    }

    static Border Tile(string name, Control value, Control below) => Ui.Card(Ui.Stack(3, Ui.T(name, 12.5, Look.P.Accent2, true), value, below), padding: new Thickness(18, 13));

    static Border Warning(string text, Control? button)
    {
        var card = Ui.Card(Ui.Line(null, Ui.T(text), button), Look.P.WarnSoft);
        card.BorderBrush = Look.P.Warn;
        return card;
    }

    Border GivePermission()
    {
        var give = Ui.Primary(asking ? L.T("Waiting for the password…", "Menunggu kata sandi…") : L.T("Give permission", "Beri izin"), () => _ = Ask(Permission.Give));
        (give.IsEnabled, give.HorizontalAlignment) = (!asking, HorizontalAlignment.Left);
        var all = Ui.Stack(12,
            Ui.T(L.T("What happens", "Yang terjadi"), 15, bold: true),
            Ui.T(L.T("Your system asks for your password. NyaPad never sees it. Then one small file is added:", "Sistemmu akan meminta kata sandi. NyaPad tidak pernah melihatnya. Lalu satu file kecil ditambahkan:")),
            Code(Permission.File),
            Ui.T(L.T("It allows whoever is logged in at this PC, and the programs they run, to make virtual controllers and keyboards. Steam's own package has the same rule. You can remove it in Settings.",
                "File itu mengizinkan siapa pun yang login di PC ini, dan program yang dijalankannya, membuat controller dan keyboard virtual. Paket Steam juga memakai aturan yang sama. Bisa dihapus lagi di Pengaturan."), 13, Look.P.Muted),
            give);
        if (note != null) all.Children.Add(Ui.T(note, 13, Look.P.Warn));
        return Ui.Card(all);
    }

    async Task Ask(Func<Task<(bool Done, string Error)>> question)
    {
        if (asking) return;
        (asking, note) = (true, null);
        Open(page, enter: false);
        var (done, error) = await question();
        asking = false;
        Program.Log.Write($"Permission: {(done ? "done" : "not done")} {error}");
        if (!done) note = error == "pkexec not found"
            ? L.T("This system has no password window (pkexec).", "Sistem ini tidak punya jendela kata sandi (pkexec).")
            : L.T("Nothing was changed. You can try again any time.", "Tidak ada yang diubah. Bisa dicoba lagi kapan saja.");
        else if (Permission.Given) host.Engine.Start();
        else if (Permission.Installed) note = L.T("The file is there, but Linux doesn't use it yet. Restart the PC once.", "Filenya sudah ada, tapi belum dipakai Linux. Restart PC sekali.");
        Open(page, enter: false);
    }

    static Border Code(string text) => new()
    {
        Background = Look.P.PadPart, BorderBrush = Look.P.CardBorder, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(12, 8),
        Child = new SelectableTextBlock { Text = text, FontSize = 12.5, Foreground = Look.P.Text, TextWrapping = TextWrapping.Wrap },
    };

    // ---------------- Buttons ----------------

    static readonly PadInput[] Inputs = [.. ButtonMap.Inputs.Where(i => i != PadInput.Touchpad)]; // the touchpad isn't read on Linux yet

    Control[] Buttons()
    {
        string[] targets = [.. Inputs.Select(Texts.Xbox), L.T("Nothing", "Tidak ada")];
        var grid = new UniformGrid { Columns = 3, ColumnSpacing = 10, RowSpacing = 6 };
        List<(PadInput From, Border Frame, ComboBox To, TextBlock Name)> rows = [];
        var filling = false;
        var reset = Ui.Ghost(L.T("Reset", "Kembalikan"), () => host.Keeper.Change(p => p with { Buttons = ButtonMap.Default }));

        foreach (var from in Inputs)
        {
            var name = Ui.T(Texts.Name(from), 13);
            var to = new ComboBox { ItemsSource = targets, HorizontalAlignment = HorizontalAlignment.Stretch, MinHeight = 34, FontSize = 13 };
            AutomationProperties.SetName(to, L.T($"{Texts.Name(from)} acts as", $"{Texts.Name(from)} menjadi"));
            to.SelectionChanged += (_, _) =>
            {
                if (filling || to.SelectedIndex < 0) return;
                PadInput? target = to.SelectedIndex < Inputs.Length ? Inputs[to.SelectedIndex] : null;
                host.Keeper.Change(p => p with { Buttons = p.Buttons.With(from, target) });
                Fill();
            };
            var line = new Grid { ColumnDefinitions = new ColumnDefinitions("104,*"), Children = { name, to } };
            Grid.SetColumn(to, 1);
            var frame = new Border { CornerRadius = new CornerRadius(14), Padding = new Thickness(10, 6), Child = line };
            rows.Add((from, frame, to, name));
            grid.Children.Add(frame);
        }

        void Fill()
        {
            filling = true;
            var map = host.Keeper.Current.Buttons;
            foreach (var r in rows)
            {
                r.To.SelectedIndex = map[r.From] is { } to ? Array.IndexOf(Inputs, to) : Inputs.Length;
                r.Name.Foreground = map[r.From] == r.From ? Look.P.Text : Look.P.Accent;
                r.Name.FontWeight = map[r.From] == r.From ? FontWeight.Normal : FontWeight.SemiBold;
            }
            reset.IsEnabled = !map.Equals(ButtonMap.Default);
            reset.Opacity = reset.IsEnabled ? 1 : 0.5;
            filling = false;
        }

        reset.Click += (_, _) => Fill();
        Fill();
        show = s =>
        {
            foreach (var r in rows) r.Frame.Background = Pressed(s.Input, r.From) ? Look.P.NavSelected : Brushes.Transparent;
        };
        return
        [
            Ui.Line(null, Intro(L.T("Buttons", "Tombol"), L.T("Left: your controller, lit while pressed. Right: what games get, with Xbox names.", "Kiri: controllermu, menyala saat ditekan. Kanan: yang diterima game, dengan nama Xbox.")), reset),
            Ui.Card(grid, padding: new Thickness(12)),
        ];
    }

    static bool Pressed(PadState s, PadInput i) => i switch
    {
        PadInput.L2 => s.LeftTrigger > 3000,
        PadInput.R2 => s.RightTrigger > 3000,
        _ => Enum.TryParse<PadButtons>(i.ToString(), out var b) && (s.Buttons & b) != 0,
    };

    static StackPanel Intro(string title, string below) => Ui.Stack(3, Ui.T(title, 22, bold: true), Ui.T(below, 13, Look.P.Muted));

    // ---------------- Sticks ----------------

    Control[] Sticks()
    {
        var (left, showLeft) = StickCard(L.T("Left stick", "Stik kiri"), p => p.LeftStick, (p, s) => p with { LeftStick = s });
        var (right, showRight) = StickCard(L.T("Right stick", "Stik kanan"), p => p.RightStick, (p, s) => p with { RightStick = s });
        var both = new UniformGrid { Columns = 2, ColumnSpacing = 14, Children = { left, right } };
        var (strength, value) = Slider(L.T("Rumble strength", "Kekuatan getaran"), 100, 5, host.Keeper.Current.Rumble, v => host.Keeper.Change(p => p with { Rumble = v }));
        show = s =>
        {
            showLeft(s.Input.LeftX, s.Input.LeftY);
            showRight(s.Input.RightX, s.Input.RightY);
        };
        return
        [
            Intro(L.T("Sticks and rumble", "Stik dan getaran"), L.T("Outline: the stick itself. Dot: what games get.", "Garis: stik aslinya. Titik: yang diterima game.")),
            both,
            Ui.Card(Ui.Line(null, Ui.Stack(2, Ui.Line(null, Ui.T(L.T("Rumble strength", "Kekuatan getaran"), 15, bold: true), value), strength), Ui.Ghost(L.T("Test", "Tes"), () => host.Engine.TestRumble()), 18)),
        ];
    }

    (Border Card, Action<short, short> Show) StickCard(string name, Func<Profile, StickSettings> get, Func<Profile, StickSettings, Profile> set)
    {
        void Change(Func<StickSettings, StickSettings> change) => host.Keeper.Change(p => set(p, change(get(p))));
        var view = new StickView(name) { HorizontalAlignment = HorizontalAlignment.Center };
        var (dead, value) = Slider($"{name}: {L.T("dead zone", "deadzone")}", StickSettings.MaxDeadZone, 1, get(host.Keeper.Current).DeadZone, v => Change(s => s with { DeadZone = v }));
        List<(StickCurve Curve, Tap Button)> curves = [];
        void Mark()
        {
            foreach (var (curve, b) in curves) Chosen(b, get(host.Keeper.Current).Curve == curve);
        }
        foreach (var (curve, text) in new[] { (StickCurve.Linear, "Normal"), (StickCurve.Smooth, L.T("Smooth", "Halus")), (StickCurve.Fast, L.T("Fast", "Cepat")) })
            curves.Add((curve, Choice(text, Ui.T(text, 13, wrap: false), () => { Change(s => s with { Curve = curve }); Mark(); })));
        Mark();
        var card = Ui.Card(Ui.Stack(12, Ui.T(name, 15, bold: true), view,
            Ui.Stack(2, Ui.Line(null, Ui.T(L.T("Dead zone", "Deadzone"), 13, Look.P.Muted), value), dead),
            Ui.Stack(8, Ui.T(L.T("Reaction", "Reaksi"), 13, Look.P.Muted), Ui.Fill(new WrapPanel(), curves.Select(c => c.Button)))));
        return (card, (x, y) => view.Show(x, y, get(host.Keeper.Current)));
    }

    static (Slider Slider, TextBlock Value) Slider(string name, int max, int step, int start, Action<int> changed)
    {
        var text = Ui.T($"{start}%", 13, bold: true, wrap: false);
        var slider = new Slider { Maximum = max, Value = start, TickFrequency = step, IsSnapToTickEnabled = true, SmallChange = step, LargeChange = step * 5 };
        AutomationProperties.SetName(slider, name);
        slider.ValueChanged += (_, e) =>
        {
            var v = (int)Math.Round(e.NewValue);
            text.Text = $"{v}%";
            changed(v);
        };
        return (slider, text);
    }

    static Tap Choice(string name, Control body, Action pick) => new(body, name, pick, Look.P.BarBg, Look.P.GhostHover, 16, new Thickness(14, 9)) { Margin = new Thickness(0, 0, 8, 0), BorderThickness = new Thickness(2) };

    static void Chosen(Tap choice, bool on)
    {
        choice.BorderBrush = on ? Look.P.Accent : Look.P.CardBorder;
        AutomationProperties.SetItemStatus(choice, on ? L.T("chosen", "terpilih") : "");
    }

    // ---------------- Settings ----------------

    Control[] Settings()
    {
        var themes = new WrapPanel { ItemSpacing = 2, LineSpacing = 8 };
        foreach (var name in Look.Names)
        {
            var p = Look.Get(name);
            var dots = Ui.Across(4, [.. new[] { p.Bg, p.Accent, p.Accent2 }.Select(c => new Border { Width = 15, Height = 15, CornerRadius = new CornerRadius(8), Background = c, BorderBrush = Look.P.PadLine, BorderThickness = new Thickness(1) })]);
            var choice = Choice(name, Ui.Across(9, dots, Ui.T(name, 13, wrap: false)), () =>
            {
                host.Change(s => s with { Theme = name });
                App.Use(name);
                Draw();
            });
            Chosen(choice, name == Look.Name);
            themes.Children.Add(choice);
        }
        var languages = new WrapPanel();
        foreach (var (code, name) in L.Languages)
        {
            var choice = Choice(name, Ui.T(name, 13, wrap: false), () =>
            {
                host.Change(s => s with { Language = code });
                L.Use(code);
                Draw();
            });
            Chosen(choice, code == L.Code);
            languages.Children.Add(choice);
        }

        var copied = Ui.T("", 12.5, Look.P.Muted);
        var copy = Ui.Ghost(L.T("Copy", "Salin"), async () =>
        {
            if (Clipboard is null) return;
            try
            {
                await Clipboard.SetTextAsync(Texts.SteamOption);
                copied.Text = L.T("Copied.", "Tersalin.");
            }
            catch (Exception e) { Program.Log.Write($"Copy: {e.Message}"); }
        });
        var steam = Ui.Stack(8, Heading(L.T("A game sees two controllers?", "Game membaca dua controller?")),
            Ui.T(L.T("Steam and some games can still read the real one. In Steam, open the game's Properties, Controller, and disable Steam Input. If that isn't enough, paste this into its Launch options:",
                "Steam dan beberapa game masih bisa membaca yang asli. Di Steam, buka Properties gamenya, Controller, lalu matikan Steam Input. Kalau belum cukup, tempel ini di Launch options:"), 13, Look.P.Muted),
            Ui.Line(null, Code(Texts.SteamOption), copy, 10), copied);

        var permission = Ui.Stack(8, Heading(L.T("Permission", "Izin")));
        if (Permission.Installed)
        {
            var take = Ui.Ghost(L.T("Remove", "Hapus"), () => _ = Ask(Permission.Take));
            take.IsEnabled = !asking;
            permission.Children.Add(Ui.Line(null, Ui.T(L.T("NyaPad's file is installed. Without it NyaPad can't make a virtual controller anymore.", "File NyaPad terpasang. Tanpa itu NyaPad tidak bisa membuat controller virtual lagi."), 13, Look.P.Muted), take));
        }
        else permission.Children.Add(Ui.T(Permission.Given ? L.T("Your system already allows virtual controllers, so NyaPad added nothing.", "Sistemmu sudah mengizinkan controller virtual, jadi NyaPad tidak menambahkan apa pun.") : L.T("Not given yet. Home has the button for it.", "Belum diberikan. Tombolnya ada di Beranda."), 13, Look.P.Muted));
        if (note != null) permission.Children.Add(Ui.T(note, 13, Look.P.Warn));

        var licenseText = new ScrollViewer { MaxHeight = 260, IsVisible = false, Content = Ui.T(Program.Resource("licenses.txt"), 12, Look.P.Muted) };
        var licenses = Ui.Ghost(L.T("Licenses", "Lisensi"), () => licenseText.IsVisible = !licenseText.IsVisible);
        return
        [
            Ui.T(L.T("Settings", "Pengaturan"), 22, bold: true),
            Ui.Card(Ui.Stack(8, Heading(L.T("Theme", "Tema")), themes, Heading(L.T("Language", "Bahasa")), languages)),
            Ui.Card(steam),
            Ui.Card(permission),
            Ui.Card(Ui.Stack(8, Ui.Line(null, Ui.Stack(2, Heading($"NyaPad {Program.Version} {L.T("for Linux", "untuk Linux")}"),
                Ui.T(L.T($"An early version, without an internet connection. Log: {Program.LogFile}", $"Versi awal, tanpa koneksi internet. Log: {Program.LogFile}"), 12.5, Look.P.Muted)), licenses), licenseText)),
        ];
    }

    static TextBlock Heading(string text) => Ui.T(text, 15, bold: true);
}
