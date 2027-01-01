using System.Diagnostics;
using System.Runtime.InteropServices;
using Nefarius.Drivers.HidHide;
using Nefarius.Drivers.HidHide.Exceptions;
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

    var ledger = new HiddenLedger(Path.Combine(dataFolder, "hidden.json"));
    var hider = new HidHideHider(hidHide, ledger, Environment.ProcessPath!);
    var restored = hider.RestoreLeftovers();
    if (ledger.DamagedCopy is { } damaged)
        Console.WriteLine($"Catatan controller tersembunyi rusak dan dipindah ke {damaged}. Kalau DS4 tidak terlihat di game, buka HidHide Configuration Client dan hapus centangnya di tab Devices.");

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
    // Ctrl+C, Ctrl+Break and closing the window end the loop, and everything is restored before the process ends.
    // Windows may not tell a console program about a shutdown. Then the next run restores the controller.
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

        using var printer = new BackgroundPrinter(Console.WriteLine);
        using var source = new SdlPadSource();
        using var session = new PadSession(() => new VigemXboxPad(vigem), hider, TimeSpan.FromSeconds(60));
        var clock = Stopwatch.StartNew();
        var latency = new LatencyMeter();

        source.Problem += printer.Print;
        source.Connected += pad =>
        {
            try
            {
                session.OnConnected(pad);
            }
            catch (HidHideException e)
            {
                printer.Print($"{pad.Name} tidak bisa disembunyikan, jadi belum dipakai: {e.Message}");
                printer.Print("Tutup HidHide Configuration Client kalau sedang terbuka, lalu sambungkan ulang controllernya.");
                return;
            }
            var battery = source.BatteryPercent(pad.Id) is { } percent ? $", baterai {percent}%" : "";
            var spare = session.ActiveId == pad.Id ? "" : " (cadangan)";
            printer.Print($"{pad.Name} tersambung lewat {(pad.IsBluetooth ? "Bluetooth" : "USB")}{battery}{spare}");
            printer.Print($"  {pad.InstanceId}");
        };
        source.Disconnected += id =>
        {
            var wasActive = id == session.ActiveId;
            session.OnDisconnected(id, clock.Elapsed);
            printer.Print(!wasActive ? "Sambungan cadangan terputus."
                : session.ActiveId == null ? "Controller terputus. Menunggu 60 detik."
                : "Sambungan terputus, pindah ke cadangan.");
        };
        source.StateChanged += (id, state, at) =>
        {
            session.OnState(id, state);
            if (id == session.ActiveId) latency.Add((SdlPadSource.NowNs - at) / 1e6);
        };
        session.RumbleRequested += source.Rumble;

        printer.Print("NyaPad siap. Sambungkan DS4. Ctrl+C untuk keluar.");
        var nextReport = TimeSpan.FromSeconds(5);
        while (!stop.IsCancellationRequested)
        {
            source.Poll();
            session.Tick(clock.Elapsed);
            if (clock.Elapsed >= nextReport)
            {
                if (latency.Count > 0)
                    printer.Print($"Waktu proses: rata-rata {latency.AverageMs:0.00} ms, maksimum {latency.MaxMs:0.00} ms ({latency.Count} input)");
                latency.Reset();
                nextReport = clock.Elapsed + TimeSpan.FromSeconds(5);
            }
            Thread.Sleep(1);
        }
        printer.Print("Menutup NyaPad dan memulihkan controller.");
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
