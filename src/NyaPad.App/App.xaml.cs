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
    SingleInstance? single;
    PadEngine? engine;
    TrayIcon? tray;
    MainWindow? window;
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
        var version = typeof(App).Assembly.GetName().Version?.ToString(3) ?? "";
        var setup = new SetupPage(engine.Start, FinishSetup);
        window = new MainWindow(() => engine.Status, new()
        {
            [Page.Home] = new HomePage(engine.Start, OpenSetup),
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
        single.OnShowRequested(ShowWindow);
        new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Background, (_, _) => tray.Show(engine.Status), Dispatcher).Start();

        log.Write($"NyaPad {version} dibuka");
        engine.Start();
        if (!settings.SetupDone) window.Open(Page.Setup);
        if (!settings.SetupDone || !e.Args.Contains("--tray")) ShowWindow();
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
            return "Selesai. Controllermu sudah terlihat lagi, dan NyaPad sedang berhenti.";
        }
        catch (Exception e)
        {
            log.Write($"Gagal memulihkan: {e}");
            return $"Belum berhasil: {e.Message}";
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
        window!.Exiting = true;
        Shutdown();
    }

    // Windows shuts down or the user logs off. The controller must be visible again before that.
    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        log.Write($"Windows ditutup ({e.ReasonSessionEnding})");
        engine?.Stop();
        if (window != null) window.Exiting = true;
        base.OnSessionEnding(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        engine?.Stop();
        tray?.Dispose();
        single?.Dispose();
        base.OnExit(e);
    }
}
