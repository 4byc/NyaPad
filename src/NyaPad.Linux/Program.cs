using System.Diagnostics;
using Avalonia;
using NyaPad.Core;
using NyaPad.Linux.Devices;

namespace NyaPad.Linux;

static class Program
{
    public static string Version { get; } = typeof(Program).Assembly.GetName().Version!.ToString(3);

    /// <summary>~/.config/NyaPad, like the Windows version's folder.</summary>
    public static string Data { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify), "NyaPad");

    public static string LogFile { get; } = Path.Combine(Data, "nyapad.log");
    public static AppLog Log { get; } = new(LogFile);

    [STAThread]
    static int Main(string[] args)
    {
        if (args.Contains("--version")) { Console.WriteLine($"NyaPad {Version}"); return 0; }
        if (args.Contains("--licenses")) { Console.Write(Resource("licenses-full.txt")); return 0; }
        Motion.Allowed = !args.Contains("--still");
        if (args.Length > 0 && !args.Contains("--text") && Motion.Allowed)
        {
            Console.WriteLine("nyapad            open the window\nnyapad --still    open it without moving parts, for slow PCs\nnyapad --text     run without a window and print what happens\nnyapad --licenses every license in full\nnyapad --version");
            return args[0] is "-h" or "--help" ? 0 : 2;
        }
        // Two at the same time would fight over the controller
        using var only = TakeTurn();
        if (only == null)
        {
            Console.Error.WriteLine("NyaPad is already running.");
            return 1;
        }
        if (args.Contains("--text")) return Text();

        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Write($"Crash: {e.ExceptionObject}");
        Log.Write($"NyaPad {Version} for Linux started, {Environment.OSVersion.Version}");
        try { return BuildAvaloniaApp().StartWithClassicDesktopLifetime([]); }
        catch (Exception e)
        {
            Log.Write($"Window: {e}");
            Console.Error.WriteLine($"The window can't be opened: {e.Message}\nTry: nyapad --text");
            return 1;
        }
    }

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont();

    public static string Resource(string name)
    {
        using var s = typeof(Program).Assembly.GetManifestResourceStream(name)!;
        return new StreamReader(s).ReadToEnd();
    }

    static FileStream? TakeTurn()
    {
        try
        {
            Directory.CreateDirectory(Data);
            return new FileStream(Path.Combine(Data, "running"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException) { return null; }
    }

    /// <summary>Runs without a window, e.g. to find out what goes wrong on a PC.</summary>
    static int Text()
    {
        using var quit = new ManualResetEventSlim();
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; quit.Set(); };
        using var term = System.Runtime.InteropServices.PosixSignalRegistration.Create(System.Runtime.InteropServices.PosixSignal.SIGTERM, s => { s.Cancel = true; quit.Set(); });
        using var engine = new PadEngine(() => EngineFactory.Build(Console.WriteLine), Processes, Console.WriteLine);
        engine.Start();
        Console.WriteLine($"NyaPad {Version}. Ctrl+C ends it.");
        PadButtons shown = 0;
        while (!quit.Wait(50))
        {
            var s = engine.Status;
            if (s.State is EngineState.DriverMissing or EngineState.Failed)
            {
                Console.WriteLine(s.State == EngineState.Failed ? s.Error : $"No permission for {Permission.Device}. Open NyaPad's window and choose Give permission.");
                return 1;
            }
            if (s.Input.Buttons == shown) continue;
            shown = s.Input.Buttons;
            Console.WriteLine($"Pressed: {shown}   battery {s.Battery}%   delay {s.DelayMs:0.00} ms");
        }
        return 0;
    }

    /// <summary>Names of the running programs.</summary>
    public static IEnumerable<string> Processes()
    {
        foreach (var p in Process.GetProcesses())
            using (p) yield return p.ProcessName;
    }
}
