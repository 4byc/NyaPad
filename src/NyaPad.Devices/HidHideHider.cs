using Nefarius.Drivers.HidHide;
using Nefarius.Drivers.HidHide.Exceptions;
using NyaPad.Core;

namespace NyaPad.Devices;

/// <summary>Hides controllers with the HidHide driver. Only undoes what it did itself.</summary>
public sealed class HidHideHider(
    IHidHideControlService hidHide, HiddenLedger ledger, string ownExePath, TimeSpan? retryDelay = null) : IDeviceHider, IDisposable
{
    const int Tries = 10;
    readonly TimeSpan wait = retryDelay ?? TimeSpan.FromMilliseconds(100);
    bool switchedOn;

    /// <summary>Lets NyaPad see hidden controllers and makes sure hiding is switched on.</summary>
    public void Prepare() => Retry(() =>
    {
        if (hidHide.IsAppListInverted)
            throw new InvalidOperationException(
                L.T("\"Inverse application cloak\" is on in HidHide, so games can still see the real controller. Turn it off in HidHide Configuration Client.", "Mode \"Inverse application cloak\" di HidHide sedang aktif, jadi game tetap bisa melihat controller asli. Matikan dulu lewat HidHide Configuration Client."));
        if (!Contains(hidHide.ApplicationPaths, ownExePath)) hidHide.AddApplicationPath(ownExePath, true);
        if (hidHide.IsActive) return;
        hidHide.IsActive = true;
        switchedOn = true;
    });

    /// <summary>Switches hiding off again if it was off before NyaPad.</summary>
    public void Dispose()
    {
        if (!switchedOn) return;
        switchedOn = false;
        Retry(() => hidHide.IsActive = false);
    }

    public void Hide(string instanceId)
    {
        try { HideNow(instanceId); }
        catch (HidHideException e) { throw new HideFailedException(e.Message, e); }
    }

    void HideNow(string instanceId)
    {
        // Already hidden, and not by us: the user did that, so it is not ours to undo later.
        if (Retry(() => Contains(hidHide.BlockedInstanceIds, instanceId))) return;
        ledger.Add(instanceId); // before hiding, so a crash in between can still be undone
        try
        {
            Retry(() => hidHide.AddBlockedInstanceId(instanceId));
        }
        catch
        {
            ledger.Remove(instanceId);
            throw;
        }
    }

    public void Unhide(string instanceId)
    {
        if (!Contains(ledger.Load(), instanceId)) return;
        Retry(() => hidHide.RemoveBlockedInstanceId(instanceId));
        ledger.Remove(instanceId);
    }

    /// <summary>Shows controllers again that an earlier run left hidden. Returns how many.</summary>
    public int RestoreLeftovers()
    {
        var ids = ledger.Load();
        foreach (var id in ids) Unhide(id);
        return ids.Count;
    }

    /// <summary>For removing NyaPad: undoes everything it did in HidHide.</summary>
    public void Forget()
    {
        RestoreLeftovers();
        foreach (var path in Retry(() => hidHide.ApplicationPaths.Where(p => p.Equals(ownExePath, StringComparison.OrdinalIgnoreCase)).ToArray()))
            Retry(() => hidHide.RemoveApplicationPath(path));
    }

    // Another program using HidHide at that moment (its own settings window, for example) makes a call fail.
    T Retry<T>(Func<T> action)
    {
        for (var attempt = 1; ; attempt++)
        {
            try { return action(); }
            catch (HidHideDriverAccessFailedException) when (attempt < Tries) { Thread.Sleep(wait); }
        }
    }

    void Retry(Action action) => Retry(() => { action(); return true; });

    static bool Contains(IEnumerable<string> list, string item) => list.Contains(item, StringComparer.OrdinalIgnoreCase);
}
