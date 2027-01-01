using Nefarius.Drivers.HidHide;
using NyaPad.Core;

namespace NyaPad.Devices;

/// <summary>Hides controllers with the HidHide driver. Only undoes what it did itself.</summary>
public sealed class HidHideHider(IHidHideControlService hidHide, HiddenLedger ledger, string ownExePath) : IDeviceHider
{
    /// <summary>Lets NyaPad see hidden controllers and makes sure hiding is switched on.</summary>
    public void Prepare()
    {
        if (hidHide.IsAppListInverted)
            throw new InvalidOperationException(
                "Mode \"Inverse application cloak\" di HidHide sedang aktif, jadi game tetap bisa melihat controller asli. Matikan dulu lewat HidHide Configuration Client.");
        if (!Contains(hidHide.ApplicationPaths, ownExePath)) hidHide.AddApplicationPath(ownExePath, true);
        if (!hidHide.IsActive) hidHide.IsActive = true;
    }

    public void Hide(string instanceId)
    {
        // Already hidden, and not by us: the user did that, so it is not ours to undo later.
        if (Contains(hidHide.BlockedInstanceIds, instanceId)) return;
        ledger.Add(instanceId); // before hiding, so a crash in between can still be undone
        hidHide.AddBlockedInstanceId(instanceId);
    }

    public void Unhide(string instanceId)
    {
        if (!Contains(ledger.Load(), instanceId)) return;
        hidHide.RemoveBlockedInstanceId(instanceId);
        ledger.Remove(instanceId);
    }

    /// <summary>Shows controllers again that an earlier run left hidden. Returns how many.</summary>
    public int RestoreLeftovers()
    {
        var ids = ledger.Load();
        foreach (var id in ids) Unhide(id);
        return ids.Count;
    }

    static bool Contains(IEnumerable<string> list, string item) => list.Contains(item, StringComparer.OrdinalIgnoreCase);
}
