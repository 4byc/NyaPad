using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NyaPad.Core;

namespace NyaPad.App;

/// <summary>Pictures of every page with sample data, for checking the look.</summary>
static class Screenshots
{
    static readonly PadState Pressed = new(PadButtons.Cross | PadButtons.Up | PadButtons.R1 | PadButtons.L3, -20000, 15000, 30000, 0, 12000, 32767);
    static readonly EngineStatus Ready = new(EngineState.Running, Pad: new PadInfo(1, "DualShock 4", "A", true), Battery: 80, Input: Pressed, Light: new Rgb(0xFF, 0x5F, 0xA2), DelayMs: 0.11, MaxDelayMs: 0.9, IdleLeft: TimeSpan.FromMinutes(9.2)) { Players = [Player(1, "DualShock 4", true, 80)] };

    static readonly Dictionary<string, EngineStatus> Samples = new()
    {
        ["siap"] = Ready,
        ["dualsense"] = Ready with { Pad = new PadInfo(1, "DualSense", "A", false), Players = [Player(1, "DualSense", false, 80)] },
        ["dua"] = Ready with { Players = [Player(1, "DualShock 4", false, 80, charging: true), Player(2, "DualSense", true, 65, pressed: true)] },
        ["lima"] = Ready with { Players = [Player(1, "DualShock 4", false, 80), Player(2, "DualSense", true, 65) with { Mode = OutputMode.PlayStation }, Player(3, "DualShock 4", true, null, connected: false), Player(4, "Gamepad (Xbox mode)", false, null) with { Pad = new PadInfo(4, "Gamepad (Xbox mode)", "A4", false, 0) { HasLight = false, HasMotion = false, MaybeDongle = true } }, Player(5, "DualSense Edge", true, 90, plays: false)] },
        ["tiga"] = Ready with { Players = [Player(1, "DualShock 4", false, 80), Player(2, "DualSense", true, 65) with { Mode = OutputMode.PlayStation, Pad = new PadInfo(2, "DualSense", "A2", true) { HasTriggers = true } }, Player(3, "Gamepad (Xbox mode)", false, null) with { Pad = new PadInfo(3, "Gamepad (Xbox mode)", "A3", false, 0) { HasLight = false, HasMotion = false, MaybeDongle = true } }] },
        ["lain"] = Ready with { Players = [Player(1, "DualShock 4", false, 80), Player(2, "Gamepad A", true, 65) with { Pad = new PadInfo(2, "Gamepad A", "A2", true, 1) }, Player(3, "Gamepad B", true, 40) with { Pad = new PadInfo(3, "Gamepad B", "A3", true, 0) { HasLight = false } }] },
        ["menunggu"] = new(EngineState.Running),
        ["terputus"] = new(EngineState.Running, WaitingForReturn: true),
        ["bentrok"] = Ready with { Conflicts = ["DS4Windows", "reWASD"], Battery = 10 },
        ["driver"] = new(EngineState.DriverMissing, MissingDriver: Driver.HidHide),
        ["gagal"] = new(EngineState.Failed, Error: "x"),
        ["tersembunyi"] = new(EngineState.Failed, Error: "x", RestoreFailed: true),
        ["mulai"] = new(EngineState.Starting),
    };

    public static void Save(string folder)
    {
        Motion.Allowed = false;
        foreach (var (code, _) in L.Languages)
        {
            L.Use(code);
            SaveAll(Path.Combine(folder, code));
        }
    }

    static void SaveAll(string folder)
    {
        Directory.CreateDirectory(folder);
        Pages(folder);
        foreach (var theme in Theme.Names)
        {
            Theme.Use(theme, Application.Current.Resources);
            var window = Make(() => Ready);
            Picture(window, Path.Combine(folder, $"tema-{theme}.png"), 1124, 731);
            window.Open(Page.Profiles);
            Picture(window, Path.Combine(folder, $"tema-{theme}-profil.png"), 1124, 731);
        }
        var news = Make(() => Samples["tiga"], update: true);
        foreach (var (size, width, height) in new[] { ("", 1124, 731), ("-kecil", 704, 511) }) Picture(news, Path.Combine(folder, $"versi-baru{size}.png"), width, height);
        news.Open(Page.Settings);
        Picture(news, Path.Combine(folder, "versi-pengaturan.png"), 1124, 931);
        Theme.Use("", Application.Current.Resources);
        foreach (var (name, status) in Samples)
        {
            var window = Make(() => status);
            Picture(window, Path.Combine(folder, $"utama-{name}.png"), 1124, 731);
            Picture(window, Path.Combine(folder, $"utama-{name}-kecil.png"), 704, 511);
            if (name is "dua" or "lima")
            {
                ((HomePage)window.PageOf(Page.Home)).AskSample();
                Picture(window, Path.Combine(folder, $"tukar-{name}.png"), 1124, 731);
                Picture(window, Path.Combine(folder, $"tukar-{name}-kecil.png"), 704, 511);
            }
            if (name is not ("dualsense" or "tiga" or "lima" or "lain" or "menunggu")) continue;
            Sample.Editing = name == "lima" ? 4 : name is "lain" or "tiga" ? 2 : 1;
            window.Open(Page.Pad);
            Picture(window, Path.Combine(folder, $"gamepad-{name}.png"), 1124, 731);
            Picture(window, Path.Combine(folder, $"gamepad-{name}-kecil.png"), 704, 611);
            window.Open(Page.Control);
            ((ControlPage)window.PageOf(Page.Control)).Open(name switch { "lain" => ControlSection.Touchpad, "lima" => ControlSection.General, _ => ControlSection.Sticks });
            Picture(window, Path.Combine(folder, $"kontrol-{name}.png"), 1124, 731);
            Picture(window, Path.Combine(folder, $"kontrol-{name}-kecil.png"), 704, 511);
            if (name != "lima") continue;
            ((ControlPage)window.PageOf(Page.Control)).Open(ControlSection.Buttons);
            Picture(window, Path.Combine(folder, "kontrol-abxy.png"), 1124, 731);
            ((ControlPage)window.PageOf(Page.Control)).Open(ControlSection.Sticks);
            Picture(window, Path.Combine(folder, "kontrol-ltrt.png"), 1124, 731);
        }
    }

    static StickDrift Drift(double rest, int releases)
    {
        var d = new StickDrift();
        var x = (short)(rest * 327.67);
        for (var i = 0; i < releases; i++)
        {
            d.Add(short.MaxValue, 0, default);
            d.Add(x, 0, TimeSpan.FromSeconds(i));
            d.Add(x, 0, TimeSpan.FromSeconds(i + 0.5));
        }
        return d;
    }

    static readonly ProfileKeeper Sample = new(new ProfileSetStore("", ""), _ => { }, _ => { });

    static readonly IReadOnlyList<RunningProgram> Apps =
    [
        .. new[] { ("arena", "Arena", "mspaint.exe"), ("browser", "Browser", "notepad.exe"), ("launcher", "Launcher", "cmd.exe"), ("player", "Player", "") }
            .Select(a => new RunningProgram(a.Item1, a.Item2, Path.Combine(Environment.SystemDirectory, a.Item3), default) { Icon = Programs.Icon(Path.Combine(Environment.SystemDirectory, a.Item3)) }),
    ];

    static readonly PlayerLinks Links = new((_, _) => { }, _ => { }, _ => { }, n => n == 2 ? new Rgb(255, 0, 0) : null, (_, _) => { }, Sample, _ => { });

    static PlayerStatus Player(int n, string name, bool bluetooth, int? battery, bool connected = true, bool plays = true, bool pressed = false, bool charging = false) =>
        new(n, new PadInfo((uint)n, name, "A" + n, bluetooth), connected, plays, battery, charging, pressed, Input: pressed || n == 1 ? Pressed : default);

    static Updates News(bool there)
    {
        var u = new Updates("1.0.0", () => Task.FromResult("""{"tag_name":"v9.9.9","html_url":"https://github.com/4byc/NyaPad/releases/tag/v9.9.9"}"""));
        if (there) u.Check().GetAwaiter().GetResult();
        return u;
    }

    static MainWindow Make(Func<EngineStatus> status, bool update = false) => new(status, new()
    {
        [Page.Home] = new HomePage(new HomeLinks(() => { }, () => { }, Links), () => null, News(update)),
        [Page.Pad] = new PadPage(Sample, new PadLinks(() => { }, _ => { }, () => { }, _ => { })),
        [Page.Profiles] = new ProfilesPage(Sample, () => { }, () => Task.FromResult(Apps)),
        [Page.Control] = new ControlPage(Sample, () => { }, () => { }, _ => { }),
        [Page.Setup] = new SetupPage(() => { }, _ => { }),
        [Page.Settings] = new SettingsPage(new Autostart(Autostart.OpenRunKey(), "contoh"), () => "", () => { }, _ => { }, _ => { }, Sample, "", "0.1.0", 10, _ => { }, true, _ => { }, false, _ => { }, new UpdateCard(News(update), false, _ => { })),
    }, Sample, () => { }, () => { });

    static void Pages(string folder)
    {
        Sample.Load();
        var window = Make(() => Ready);
        var control = (ControlPage)window.PageOf(Page.Control);
        window.Open(Page.Control);
        control.Open(ControlSection.Light);
        foreach (var (name, light) in new Dictionary<string, LightSettings>
        {
            ["bawaan"] = new(),
            ["pink"] = new() { Color = new(0xFF, 0x5F, 0xA2), Brightness = 70, Mode = LightMode.Breathing, LowBatteryWarning = true },
            ["pelangi"] = new() { Mode = LightMode.Rainbow },
        })
        {
            Sample.Change(p => p with { Light = light });
            Picture(window, Path.Combine(folder, $"lampu-{name}.png"), 1124, 731);
            Picture(window, Path.Combine(folder, $"lampu-{name}-kecil.png"), 704, 511);
        }
        Sample.Change(_ => new Profile());
        control.Open(ControlSection.General);
        Picture(window, Path.Combine(folder, "kontrol-bawaan.png"), 1124, 731);
        Sample.Change(p => p with
        {
            Buttons = p.Buttons.With(PadInput.Cross, PadInput.L2).With(PadInput.Circle, null),
            LeftStick = new() { DeadZone = 20, Curve = StickCurve.Smooth },
            Rumble = 40,
            Touchpad = new() { Layout = TouchLayout.Corners, Mouse = true },
            Gyro = new() { Mode = GyroMode.WhileL2 },
        });
        for (var i = 0; i < 6; i++)
        {
            control.Open((ControlSection)i);
            Picture(window, Path.Combine(folder, $"kontrol-{i}.png"), 1124, 731);
            Picture(window, Path.Combine(folder, $"kontrol-{i}-kecil.png"), 704, 1000);
        }
        control.Open(ControlSection.Touchpad);
        Sample.Change(p => p with { Touchpad = new(), Buttons = p.Buttons.With(PadInput.Touchpad, PadInput.Share) });
        Picture(window, Path.Combine(folder, "kontrol-utuh.png"), 1124, 731);
        Sample.Change(p => p with { Touchpad = new() { Mouse = true } });
        control.Open(ControlSection.Touchpad);
        Picture(window, Path.Combine(folder, "kontrol-laptop.png"), 1124, 731);
        control.Open(ControlSection.Check);
        var check = ((ControlPage)window.PageOf(Page.Control)).Check;
        check.Use(Drift(0.6, 3), Drift(4.2, 3));
        Picture(window, Path.Combine(folder, "kontrol-drift.png"), 1124, 731);
        check.Use(Drift(0.6, 2), Drift(4.2, 1));
        Picture(window, Path.Combine(folder, "kontrol-tes.png"), 704, 2350);
        Sample.Change(_ => new Profile { Output = OutputMode.Native });
        control.Open(ControlSection.Buttons);
        Picture(window, Path.Combine(folder, "kontrol-asli.png"), 1124, 731);
        control.Open(ControlSection.Light);
        Picture(window, Path.Combine(folder, "lampu-asli.png"), 704, 800);
        Sample.Change(_ => new Profile());
        window.Open(Page.Profiles);
        Picture(window, Path.Combine(folder, "profil-bawaan.png"), 1124, 731);
        foreach (var (name, game) in new[] { ("Fighting", "arena"), ("Adventure", "adventure"), ("Desktop", null) })
        {
            Sample.Add(name);
            if (game != null) Sample.AddGame(Sample.Active.Id, game);
        }
        foreach (var game in (string[])["ringside", "knockout"]) Sample.AddGame(Sample.Set.Items[1].Id, game);
        Sample.Select(Sample.Set.Items[1].Id);
        Sample.Follow(["arena"]);
        Sample.Change(p => p with { Output = OutputMode.PlayStation });
        Picture(window, Path.Combine(folder, "profil.png"), 1124, 731);
        Picture(window, Path.Combine(folder, "profil-kecil.png"), 704, 661);
        window.Open(Page.Control);
        Sample.Editing = 2;
        control.Open(ControlSection.Sticks);
        Picture(window, Path.Combine(folder, "p2-sama.png"), 1124, 731);
        Sample.MakeOwn(2);
        Picture(window, Path.Combine(folder, "p2-sendiri.png"), 1124, 731);
        control.Open(ControlSection.General);
        Picture(window, Path.Combine(folder, "p2-mode.png"), 704, 661);
        window.Open(Page.Settings);
        Picture(window, Path.Combine(folder, "pengaturan.png"), 1124, 731);
        Picture(window, Path.Combine(folder, "pengaturan-kecil.png"), 704, 511);
        ((SettingsPage)window.PageOf(Page.Settings)).Reset.Ask();
        Picture(window, Path.Combine(folder, "pengaturan-reset.png"), 704, 1150);
        var steps = new Dictionary<string, EngineStatus>
        {
            ["driver"] = Samples["driver"],
            ["controller"] = Samples["menunggu"],
            ["bentrok"] = Ready with { Conflicts = ["DS4Windows", ConflictCheck.Steam] },
            ["tes"] = Ready,
            ["selesai"] = Ready with { Input = new(PadButtons.Circle | PadButtons.Square | PadButtons.Triangle, 0, 0, 30000, 0, 0, 0) },
        };
        var status = Ready;
        window = Make(() => status);
        foreach (var (name, s) in steps)
        {
            status = s;
            window.Open(Page.Setup);
            Picture(window, Path.Combine(folder, $"setup-{name}.png"), 1124, 731);
            Picture(window, Path.Combine(folder, $"setup-{name}-kecil.png"), 704, 511);
        }
    }

    static void Picture(MainWindow window, string file, int width, int height)
    {
        window.Refresh();
        var root = (FrameworkElement)window.Content;
        root.Measure(new Size(width, height));
        root.Arrange(new Rect(0, 0, width, height));
        root.UpdateLayout();
        var image = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        image.Render(root);
        var png = new PngBitmapEncoder { Frames = { BitmapFrame.Create(image) } };
        using var stream = File.Create(file);
        png.Save(stream);
    }
}
