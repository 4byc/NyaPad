using System.Diagnostics;
using System.Runtime.InteropServices;
using NyaPad.Core;
using NyaPad.Devices;

using var single = new Mutex(initiallyOwned: true, "NyaPad", out var first);
if (!first)
{
    Console.Error.WriteLine("NyaPad sudah berjalan.");
    return 3;
}

var dataFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NyaPad");
if (args is ["pulihkan"])
{
    Console.WriteLine($"{EngineFactory.Restore(dataFolder, Environment.ProcessPath!)} controller dipulihkan.");
    return 0;
}

using var printer = new BackgroundPrinter(Console.WriteLine);
using var stop = new ManualResetEventSlim();
using var stopped = new ManualResetEventSlim();
using var engine = new PadEngine(() => EngineFactory.Build(dataFolder, Environment.ProcessPath!),
    () => Process.GetProcesses().Select(p => p.ProcessName), printer.Print);
// The engine must not be stopped in here: SDL waits for this handler to return while it shuts down.
void Stop(PosixSignalContext c)
{
    c.Cancel = true;
    stop.Set();
    if (c.Signal == PosixSignal.SIGHUP) stopped.Wait(TimeSpan.FromSeconds(3)); // Windows ends the program when this returns
}
using var sigint = PosixSignalRegistration.Create(PosixSignal.SIGINT, Stop);
using var sigquit = PosixSignalRegistration.Create(PosixSignal.SIGQUIT, Stop);
using var sighup = PosixSignalRegistration.Create(PosixSignal.SIGHUP, Stop);
engine.Start();
stop.Wait();
engine.Stop();
stopped.Set();
return 0;
