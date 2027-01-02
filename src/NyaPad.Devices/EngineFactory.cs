using Nefarius.Drivers.HidHide;
using Nefarius.ViGEm.Client;
using Nefarius.ViGEm.Client.Exceptions;
using NyaPad.Core;

namespace NyaPad.Devices;

public static class EngineFactory
{
    public static EngineParts Build(string dataFolder, string exePath, Action<string>? log = null, bool others = false)
    {
        var (hider, ledger) = Hider(dataFolder, exePath);
        var restored = hider.RestoreLeftovers();

        ViGEmClient vigem;
        try { vigem = new ViGEmClient(); }
        catch (VigemBusNotFoundException) { throw new DriverMissingException(Driver.ViGEmBus); }
        try
        {
            hider.Prepare();
        }
        catch
        {
            vigem.Dispose();
            throw;
        }
        return new EngineParts(mode => mode == OutputMode.PlayStation ? new VigemDs4Pad(vigem) : new VigemXboxPad(vigem), new GroupHider(hider, XusbDevice.Parts), () => Source(log, others), restored, ledger.DamagedCopy, new Resources(hider, vigem), new WindowsMouse());
    }

    static IPadSource Source(Action<string>? log, bool others)
    {
        var sdl = new SdlPadSource(log, others);
        return others ? new PadSources(sdl, new XusbPadSource(() => sdl.NowNs, log)) : sdl;
    }

    /// <summary>Shows every controller again that NyaPad hid. Only while the engine is stopped. Returns how many.</summary>
    public static int Restore(string dataFolder, string exePath) => Hider(dataFolder, exePath).Hider.RestoreLeftovers();

    /// <summary>For removing NyaPad: leaves nothing of it in HidHide.</summary>
    public static void Forget(string dataFolder, string exePath) => Hider(dataFolder, exePath).Hider.Forget();

    static (HidHideHider Hider, HiddenLedger Ledger) Hider(string dataFolder, string exePath)
    {
        var hidHide = new HidHideControlService();
        if (!hidHide.IsInstalled || !hidHide.IsOperational) throw new DriverMissingException(Driver.HidHide);
        var ledger = new HiddenLedger(Path.Combine(dataFolder, "hidden.json"));
        return (new HidHideHider(hidHide, ledger, exePath), ledger);
    }

    sealed class Resources(HidHideHider hider, ViGEmClient vigem) : IDisposable
    {
        public void Dispose()
        {
            try { hider.Dispose(); }
            finally { vigem.Dispose(); }
        }
    }
}
