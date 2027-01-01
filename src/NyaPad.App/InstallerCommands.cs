using System.ComponentModel;
using System.Diagnostics;
using NyaPad.Core;
using NyaPad.Devices;

namespace NyaPad.App;

/// <summary>What the installer asks of the installed NyaPad, without a window.</summary>
static class InstallerCommands
{
    static readonly TimeSpan Patience = TimeSpan.FromSeconds(15);

    /// <summary>Closes the running NyaPad, which shows the controller again. False if it is still there.</summary>
    public static bool Quit(string exe)
    {
        QuitRequest.Send();
        var gone = true;
        foreach (var p in Process.GetProcessesByName("NyaPad"))
            using (p)
                try
                {
                    if (p.Id != Environment.ProcessId && string.Equals(p.MainModule?.FileName, exe, StringComparison.OrdinalIgnoreCase))
                        gone &= p.WaitForExit(Patience);
                }
                catch (Exception e) when (e is InvalidOperationException or Win32Exception) { } // just closed, or not ours to see
        return gone;
    }

    /// <summary>Removes what NyaPad left outside its folder. Settings and profiles stay.</summary>
    public static bool Uninstall(string data, string exe, Action<string> log)
    {
        if (!Quit(exe)) return false;
        using (var run = Autostart.OpenRunKey()) new Autostart(run, exe).Set(false);
        try { EngineFactory.Forget(data, exe); }
        catch (DriverMissingException) { } // no HidHide, so nothing of ours in it
        catch (Exception e)
        {
            log($"Removing NyaPad from HidHide failed: {e}");
            return false;
        }
        log("NyaPad removed from HidHide and autostart");
        return true;
    }
}
