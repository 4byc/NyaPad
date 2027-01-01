using System.Diagnostics;
using System.Runtime.InteropServices;
using Nefarius.Drivers.HidHide;
using Nefarius.ViGEm.Client;
using Nefarius.ViGEm.Client.Exceptions;
using NyaPad.Core;
using NyaPad.Devices;

const int Failed = 1, DriverMissing = 2, AlreadyRunning = 3;

using var single = new Mutex(initiallyOwned: true, "NyaPad", out var first);
if (!first) return Fail("NyaPad sudah berjalan.", AlreadyRunning);

var dataFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NyaPad");

try
{
    var hidHide = new HidHideControlService();
    if (!hidHide.IsInstalled || !hidHide.IsOperational)
        return Fail("Driver HidHide tidak ditemukan atau tidak aktif. Pasang dulu: https://github.com/nefarius/HidHide/releases", DriverMissing);

    var hider = new HidHideHider(hidHide, new HiddenLedger(Path.Combine(dataFolder, "hidden.json")), Environment.ProcessPath!);
    var restored = hider.RestoreLeftovers();

    if (args is ["pulihkan"])
    {
        Console.WriteLine(restored == 0 ? "Tidak ada controller yang perlu dipulihkan." : $"{restored} controller dipulihkan.");
        return 0;
    }
    if (args.Length > 0) return Fail("Perintah yang ada: pulihkan", Failed);
    if (restored > 0) Console.WriteLine($"{restored} controller dari sesi sebelumnya dipulihkan.");

    using var vigem = new ViGEmClient();
    hider.Prepare();
    Run(hider, vigem);
    return 0;
}
catch (VigemBusNotFoundException)
{
    return Fail("Driver ViGEmBus tidak ditemukan. Pasang dulu: https://github.com/nefarius/ViGEmBus/releases", DriverMissing);
}
catch (Exception e)
{
    Directory.CreateDirectory(dataFolder);
    File.AppendAllText(Path.Combine(dataFolder, "error.log"), $"{DateTime.Now:s} {e}{Environment.NewLine}");
    return Fail($"{e.Message}\nKalau controller tidak terlihat di Windows, jalankan: NyaPad.Console pulihkan", Failed);
}

static void Run(HidHideHider hider, ViGEmClient vigem)
{
    // Ctrl+C, closing the window and logging off all end the loop, and then wait until everything is restored.
    using var stop = new CancellationTokenSource();
    using var done = new ManualResetEventSlim();
    void Stop(PosixSignalContext c)
    {
        c.Cancel = true;
        stop.Cancel();
        if (c.Signal is PosixSignal.SIGHUP or PosixSignal.SIGTERM) done.Wait(TimeSpan.FromSeconds(4)); // Windows ends the process once we return
    }
    using var sigint = PosixSignalRegistration.Create(PosixSignal.SIGINT, Stop);
    using var sigquit = PosixSignalRegistration.Create(PosixSignal.SIGQUIT, Stop); // Ctrl+Break
    using var sighup = PosixSignalRegistration.Create(PosixSignal.SIGHUP, Stop);
    using var sigterm = PosixSignalRegistration.Create(PosixSignal.SIGTERM, Stop);

    try
    {
        foreach (var name in ConflictCheck.Find(Process.GetProcesses().Select(p => p.ProcessName)))
            Console.WriteLine($"Perhatian: {name} sedang berjalan dan bisa bikin input dobel.");

        using var source = new SdlPadSource();
        using var session = new PadSession(() => new VigemXboxPad(vigem), hider, TimeSpan.FromSeconds(60));
        var clock = Stopwatch.StartNew();
        var latency = new LatencyMeter();

        source.Problem += Console.WriteLine;
        source.Connected += pad =>
        {
            session.OnConnected(pad);
            var battery = source.BatteryPercent(pad.Id) is { } percent ? $", baterai {percent}%" : "";
            var spare = session.ActiveId == pad.Id ? "" : " (cadangan)";
            Console.WriteLine($"{pad.Name} tersambung lewat {(pad.IsBluetooth ? "Bluetooth" : "USB")}{battery}{spare}");
            Console.WriteLine($"  {pad.InstanceId}");
        };
        source.Disconnected += id =>
        {
            var wasActive = id == session.ActiveId;
            session.OnDisconnected(id, clock.Elapsed);
            Console.WriteLine(!wasActive ? "Sambungan cadangan terputus."
                : session.ActiveId == null ? "Controller terputus. Menunggu 60 detik."
                : "Sambungan terputus, pindah ke cadangan.");
        };
        source.StateChanged += (id, state, at) =>
        {
            session.OnState(id, state);
            if (id == session.ActiveId) latency.Add((SdlPadSource.NowNs - at) / 1e6);
        };
        session.RumbleRequested += source.Rumble;

        Console.WriteLine("NyaPad siap. Sambungkan DS4. Ctrl+C untuk keluar.");
        var nextReport = TimeSpan.FromSeconds(5);
        while (!stop.IsCancellationRequested)
        {
            source.Poll();
            session.Tick(clock.Elapsed);
            if (clock.Elapsed >= nextReport)
            {
                if (latency.Count > 0)
                    Console.WriteLine($"Waktu proses: rata-rata {latency.AverageMs:0.00} ms, maksimum {latency.MaxMs:0.00} ms ({latency.Count} input)");
                latency.Reset();
                nextReport = clock.Elapsed + TimeSpan.FromSeconds(5);
            }
            Thread.Sleep(1);
        }
        Console.WriteLine("Menutup NyaPad dan memulihkan controller.");
    }
    finally
    {
        // The usings above have already run here: the session is gone and the controller is visible again.
        done.Set();
    }
}

static int Fail(string message, int code)
{
    Console.Error.WriteLine(message);
    return code;
}
