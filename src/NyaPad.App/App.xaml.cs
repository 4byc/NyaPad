using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using NyaPad.Core;
using NyaPad.Devices;

namespace NyaPad.App;

// Options:
//   --tray                 start without showing the window
//   --screenshot <folder>  save pictures of every page with sample data and exit; touches no controller
//   --quit                 close the running NyaPad (used by the installer before an update)
//   --uninstall            the same, and remove NyaPad from HidHide and autostart (used when it is removed)
partial class App : Application
{
    static readonly string Data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NyaPad");
    static readonly string SettingsFile = Path.Combine(Data, "settings.json");
    static string Exe => Environment.ProcessPath!;

    readonly AppLog log = new(Path.Combine(Data, "nyapad.log"));
    readonly EngineAlert alert = new();
    readonly BatteryAlerts batteryAlerts = new();
    readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
    SingleInstance? single;
    IDisposable? quitting;
    PadEngine? engine;
    TrayIcon? tray;
    MainWindow? window;
    ProfileKeeper? profile;
    Updates? updates;
    AppSettings settings = new();
    Action openSetup = () => { }; // of the current pages; they are built again when the language or theme changes

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        Theme.Use("", Resources);
        if (e.Args is ["--screenshot", var folder])
        {
            Screenshots.Save(folder);
            Shutdown();
            return;
        }

        if (e.Args is ["--quit"] or ["--uninstall"])
        {
            Shutdown((e.Args[0] == "--quit" ? InstallerCommands.Quit(Exe) : InstallerCommands.Uninstall(Data, Exe, log.Write)) ? 0 : 1);
            return;
        }

        single = SingleInstance.Claim();
        if (single == null)
        {
            Shutdown();
            return;
        }

        settings = AppSettings.Load(SettingsFile);
        L.Use(settings.Language);
        Theme.Use(settings.Theme, Resources);
        try
        {
            Start(e.Args);
        }
        catch (Exception x)
        {
            // Without this, a NyaPad without window or icon would stay and block every later one
            log.Write($"Could not start: {x}");
            MessageBox.Show(L.T("NyaPad couldn't start. Try opening it again. If it still fails, see nyapad.log in the folder %APPDATA%\\NyaPad.", "NyaPad gagal dibuka. Coba buka lagi. Kalau masih gagal, lihat nyapad.log di folder %APPDATA%\\NyaPad."), "NyaPad", MessageBoxButton.OK, MessageBoxImage.Error);
            if (window != null) window.Exiting = true;
            Shutdown(1);
        }
    }

    void Start(string[] args)
    {
        DispatcherUnhandledException += (_, x) =>
        {
            log.Write($"Window error: {x.Exception}");
            x.Handled = true; // the controller keeps working; a drawing error is no reason to stop a game
        };
        AppDomain.CurrentDomain.UnhandledException += (_, x) =>
        {
            log.Write($"Stopped by an error: {x.ExceptionObject}");
            engine?.Stop();
        };

        engine = new PadEngine(() => EngineFactory.Build(Data, Exe, log.Write, settings.OtherPads), ProcessNames, log.Write) { IdleOff = TimeSpan.FromMinutes(settings.IdleMinutes), PlayerColors = settings.PlayerColors ?? [], PlayerNumbers = settings.PlayerNumbers ?? [] };
        engine.NumbersChosen += n => Dispatcher.BeginInvoke(() =>
        {
            settings = settings with { PlayerNumbers = new(n) };
            settings.Save(SettingsFile);
        });
        var store = new ProfileSetStore(Path.Combine(Data, "profiles.json"), Path.Combine(Data, "profil.json"));
        profile = new ProfileKeeper(store, p => engine.Profile = p, log.Write);
        profile.PlayersChanged += p => engine.PlayerProfiles = p;
        profile.EditingChanged += n => engine.Watch = n;
        profile.Load();
        if (store.Problem != null) log.Write(store.Problem);
        new DispatcherTimer(TimeSpan.FromMilliseconds(500), DispatcherPriority.Background, (_, _) => profile.Flush(), Dispatcher).Start();
        var version = typeof(App).Assembly.GetName().Version?.ToString(3) ?? "";
        updates = new Updates(version, UpdateCard.Ask, log.Write);
        Action<int> openPlayer = _ => { }; // on the current pages
        var players = new PlayerLinks(engine.SetNumber, id => engine.TestRumble(id), id => engine.Disconnect(id),
            n => settings.PlayerColors?.TryGetValue(n, out var c) == true ? c : null, SetPlayerColor, profile, n => openPlayer(n));
        ControlPage? controls = null; // the last one made, to open the new one at the same part
        window = new MainWindow(() => engine.Status, Pages(), profile, () => openSetup(), NextTheme);

        Dictionary<Page, IPage> Pages()
        {
            var setup = new SetupPage(engine.Start, FinishSetup);
            var control = new ControlPage(profile, TestRumble, () => window!.Open(Page.Pad), n => SetPlayerColor(n, null));
            if (controls != null) control.Open(controls.Section);
            controls = control;
            openSetup = OpenSetup;
            openPlayer = n =>
            {
                profile.Editing = n;
                window!.Open(Page.Pad);
            };
            return new()
            {
                [Page.Home] = new HomePage(new HomeLinks(engine.Start, OpenSetup, players), () => store.Problem, updates),
                [Page.Pad] = new PadPage(profile, new PadLinks(GoHome, OpenControl, TestRumble, id => engine.Disconnect(id))),
                [Page.Profiles] = new ProfilesPage(profile, GoHome, () => Task.Run(Programs.Open)),
                [Page.Control] = control,
                [Page.Setup] = setup,
                [Page.Settings] = new SettingsPage(new Autostart(Autostart.OpenRunKey(), Exe), Restore, engine.Start, SetLanguage, SetTheme, profile, Data, version, settings.IdleMinutes, SetIdle, settings.BatteryNotice, SetBatteryNotice, settings.OtherPads, SetOtherPads, new UpdateCard(updates, settings.CheckUpdates, SetCheckUpdates)),
            };

            void TestRumble()
            {
                var pad = profile.Editing == 1 ? null : engine.Status.Players.FirstOrDefault(p => p.Number == profile.Editing && p.Connected)?.Pad.Id;
                if (profile.Editing == 1 || pad != null) engine.TestRumble(pad);
            }

            void GoHome() => window!.Open(Page.Home);

            void OpenControl(ControlSection section)
            {
                control.Open(section);
                window!.Open(Page.Control);
            }

            void OpenSetup()
            {
                setup.Restart();
                engine.Start();
                window!.Open(Page.Setup);
            }
        }

        void SetLanguage(string code)
        {
            L.Use(code);
            settings = settings with { Language = L.Code };
            window!.SetPages(Pages(), Page.Settings);
            tray!.SetMenu();
            settings.Save(SettingsFile);
        }

        void SetIdle(int minutes)
        {
            engine!.IdleOff = TimeSpan.FromMinutes(minutes);
            settings = settings with { IdleMinutes = minutes };
            settings.Save(SettingsFile);
        }

        void SetPlayerColor(int number, Rgb? color)
        {
            if (color == null && settings.PlayerColors?.ContainsKey(number) != true) return;
            var colors = new Dictionary<int, Rgb>(settings.PlayerColors ?? []);
            if (color is { } c) colors[number] = c;
            else colors.Remove(number);
            settings = settings with { PlayerColors = colors };
            engine!.PlayerColors = colors;
            settings.Save(SettingsFile);
        }

        void SetOtherPads(bool on)
        {
            settings = settings with { OtherPads = on };
            settings.Save(SettingsFile);
            var running = engine!.Status.State == EngineState.Running;
            engine.Stop(); // it looks for controllers only at its start
            if (running) engine.Start();
        }

        void SetCheckUpdates(bool on)
        {
            settings = settings with { CheckUpdates = on };
            settings.Save(SettingsFile);
        }

        void SetBatteryNotice(bool on)
        {
            settings = settings with { BatteryNotice = on };
            settings.Save(SettingsFile);
        }

        void SetTheme(string name)
        {
            if (name == Theme.Name) return;
            window!.ChangeLook(() =>
            {
                Theme.Use(name, Resources);
                window.SetPages(Pages(), window.CurrentPage);
            });
            settings = settings with { Theme = Theme.Name };
            settings.Save(SettingsFile);
        }

        void NextTheme() => SetTheme(Theme.Names[(Theme.Names.ToList().IndexOf(Theme.Name) + 1) % Theme.Names.Count]);

        window.HiddenToTray += ShowTrayHint;
        tray = new TrayIcon(ShowWindow, Exit, () => engine.Disconnect(), profile);
        single!.OnShowRequested(ShowWindow);
        quitting = QuitRequest.Listen(() => Dispatcher.BeginInvoke(Exit));
        new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Background, (_, _) => ShowStatus(), Dispatcher).Start();

        var looking = false;
        new DispatcherTimer(TimeSpan.FromSeconds(2), DispatcherPriority.Background, async (_, _) =>
        {
            if (looking || !profile.Following && profile.Set.Items.All(i => !i.Games.Any())) return;
            looking = true;
            try { profile.Follow(await Task.Run(() => ProcessNames().ToArray()), clock.Elapsed); }
            catch (InvalidOperationException) { } // a program closed while it was being read; the next look is soon
            finally { looking = false; }
        }, Dispatcher).Start();

        log.Write($"NyaPad {version} opened");
        engine.Start();
        if (settings.CheckUpdates) _ = CheckLater();
        if (!settings.SetupDone) window.Open(Page.Setup);
        if (!settings.SetupDone || !args.Contains("--tray")) ShowWindow();
    }

    // Right after the PC starts there may be no internet yet
    async Task CheckLater()
    {
        await Task.Delay(TimeSpan.FromSeconds(10));
        await updates!.Check();
    }

    void ShowStatus()
    {
        var status = engine!.Status;
        tray!.Show(status);
        if (alert.Next(status) is { } text && !window!.IsActive) tray.Say(text);
        var low = batteryAlerts.Next(status, clock.Elapsed);
        if (low.Count == 0 || !settings.BatteryNotice) return;
        log.Write("Battery notice: " + string.Join(", ", status.Players.Select(p => $"P{p.Number} {p.Battery}%")));
        tray.Say(string.Join("\n", low));
    }

    void FinishSetup(bool goHome)
    {
        if (!settings.SetupDone)
        {
            settings = settings with { SetupDone = true };
            settings.Save(SettingsFile);
        }
        if (goHome) window!.Open(Page.Home);
    }

    string Restore()
    {
        engine!.Stop();
        try
        {
            EngineFactory.Restore(Data, Exe);
            engine.MarkRestored();
            return L.T("Done. Your controller is visible again, and NyaPad is stopped.", "Selesai. Controllermu sudah terlihat lagi, dan NyaPad sedang berhenti.");
        }
        catch (Exception e)
        {
            log.Write($"Restore failed: {e}");
            return L.T("That didn't work yet. Close HidHide Configuration Client if it's open, then try again.", "Belum berhasil. Tutup HidHide Configuration Client kalau sedang terbuka, lalu coba lagi.");
        }
    }

    static IEnumerable<string> ProcessNames()
    {
        foreach (var p in Process.GetProcesses())
            using (p) yield return p.ProcessName;
    }

    void ShowWindow() => SingleInstance.BringToFront(window!);

    void ShowTrayHint()
    {
        if (settings.TrayHintShown) return;
        tray!.Say(L.T("NyaPad keeps running here. Click this icon to open it again.", "NyaPad tetap jalan di sini. Klik ikon ini untuk membukanya lagi."));
        settings = settings with { TrayHintShown = true };
        settings.Save(SettingsFile);
    }

    new void Exit()
    {
        engine!.Stop();
        if (engine.Status.RestoreFailed)
            MessageBox.Show(L.T("Your controller may still be hidden from games. Close HidHide Configuration Client if it's open, then open NyaPad again to restore it.", "Controllermu mungkin masih tersembunyi dari game. Tutup HidHide Configuration Client kalau sedang terbuka, lalu buka NyaPad lagi supaya controllernya dipulihkan."), "NyaPad", MessageBoxButton.OK, MessageBoxImage.Warning);
        window!.Exiting = true;
        Shutdown();
    }

    // Windows shuts down or the user logs off. The controller must be visible again before that.
    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        log.Write($"Windows is closing ({e.ReasonSessionEnding})");
        engine?.Stop();
        profile?.Flush();
        if (window != null) window.Exiting = true;
        base.OnSessionEnding(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        engine?.Stop();
        profile?.Flush();
        tray?.Dispose();
        quitting?.Dispose();
        single?.Dispose();
        base.OnExit(e);
    }
}
