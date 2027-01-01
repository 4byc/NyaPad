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
partial class App : Application
{
    static readonly string Data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NyaPad");
    static readonly string SettingsFile = Path.Combine(Data, "settings.json");
    static string Exe => Environment.ProcessPath!;

    readonly AppLog log = new(Path.Combine(Data, "nyapad.log"));
    readonly EngineAlert alert = new();
    SingleInstance? single;
    PadEngine? engine;
    TrayIcon? tray;
    MainWindow? window;
    ProfileKeeper? profile;
    AppSettings settings = new();

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        Theme.Apply(Resources);
        if (e.Args is ["--screenshot", var folder])
        {
            Screenshots.Save(folder);
            Shutdown();
            return;
        }

        single = SingleInstance.Claim();
        if (single == null)
        {
            Shutdown();
            return;
        }

        try
        {
            Start(e.Args);
        }
        catch (Exception x)
        {
            // Without this, a NyaPad without window or icon would stay and block every later one
            log.Write($"Gagal dibuka: {x}");
            MessageBox.Show("NyaPad gagal dibuka. Coba buka lagi. Kalau masih gagal, lihat nyapad.log di folder %APPDATA%\\NyaPad.", "NyaPad", MessageBoxButton.OK, MessageBoxImage.Error);
            if (window != null) window.Exiting = true;
            Shutdown(1);
        }
    }

    void Start(string[] args)
    {
        DispatcherUnhandledException += (_, x) =>
        {
            log.Write($"Error tampilan: {x.Exception}");
            x.Handled = true; // the controller keeps working; a drawing error is no reason to stop a game
        };
        AppDomain.CurrentDomain.UnhandledException += (_, x) =>
        {
            log.Write($"Berhenti karena error: {x.ExceptionObject}");
            engine?.Stop();
        };

        settings = AppSettings.Load(SettingsFile);
        engine = new PadEngine(() => EngineFactory.Build(Data, Exe), ProcessNames, log.Write);
        var store = new ProfileStore(Path.Combine(Data, "profil.json"));
        profile = new ProfileKeeper(store, p => engine.Profile = p, log.Write);
        profile.Load();
        if (store.Problem != null) log.Write(store.Problem);
        new DispatcherTimer(TimeSpan.FromMilliseconds(500), DispatcherPriority.Background, (_, _) => profile.Flush(), Dispatcher).Start();
        var version = typeof(App).Assembly.GetName().Version?.ToString(3) ?? "";
        var setup = new SetupPage(engine.Start, FinishSetup);
        window = new MainWindow(() => engine.Status, new()
        {
            [Page.Home] = new HomePage(engine.Start, OpenSetup, store.Problem),
            [Page.Light] = new LightPage(profile),
            [Page.Setup] = setup,
            [Page.Settings] = new SettingsPage(new Autostart(Autostart.OpenRunKey(), Exe), OpenSetup, Restore, engine.Start, Data, version),
        });
        void OpenSetup()
        {
            setup.Restart();
            engine.Start();
            window!.Open(Page.Setup);
        }
        window.HiddenToTray += ShowTrayHint;
        tray = new TrayIcon(ShowWindow, Exit);
        single!.OnShowRequested(ShowWindow);
        new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Background, (_, _) => ShowStatus(), Dispatcher).Start();

        log.Write($"NyaPad {version} dibuka");
        engine.Start();
        if (!settings.SetupDone) window.Open(Page.Setup);
        if (!settings.SetupDone || !args.Contains("--tray")) ShowWindow();
    }

    void ShowStatus()
    {
        var status = engine!.Status;
        tray!.Show(status);
        if (alert.Next(status) is { } text && !window!.IsActive) tray.Say(text);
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
            return "Selesai. Controllermu sudah terlihat lagi, dan NyaPad sedang berhenti.";
        }
        catch (Exception e)
        {
            log.Write($"Gagal memulihkan: {e}");
            return "Belum berhasil. Tutup HidHide Configuration Client kalau sedang terbuka, lalu coba lagi.";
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
        tray!.Say("NyaPad tetap jalan di sini. Klik ikon ini untuk membukanya lagi.");
        settings = settings with { TrayHintShown = true };
        settings.Save(SettingsFile);
    }

    new void Exit()
    {
        engine!.Stop();
        if (engine.Status.RestoreFailed)
            MessageBox.Show("Controllermu mungkin masih tersembunyi dari game. Tutup HidHide Configuration Client kalau sedang terbuka, lalu buka NyaPad lagi supaya controllernya dipulihkan.", "NyaPad", MessageBoxButton.OK, MessageBoxImage.Warning);
        window!.Exiting = true;
        Shutdown();
    }

    // Windows shuts down or the user logs off. The controller must be visible again before that.
    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        log.Write($"Windows ditutup ({e.ReasonSessionEnding})");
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
        single?.Dispose();
        base.OnExit(e);
    }
}
