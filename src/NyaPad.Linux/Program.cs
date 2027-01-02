using System.Diagnostics;
using System.Reflection;
using NyaPad.Core;
using NyaPad.Linux.Devices;

namespace NyaPad.Linux;

static class Program
{
    public static string Version { get; } = typeof(Program).Assembly.GetName().Version!.ToString(3);

    /// <summary>~/.config/NyaPad, like the Windows version's folder.</summary>
    public static string Data { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify), "NyaPad");

    [STAThread]
    static int Main(string[] args)
    {
        if (args.Contains("--version")) { Console.WriteLine($"NyaPad {Version}"); return 0; }
        if (args.Contains("--text")) return Text();
        return 0;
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
