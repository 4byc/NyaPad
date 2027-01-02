namespace NyaPad.Core;

/// <summary>Hides everything that belongs to a controller. One in Xbox mode is there twice: for XInput and as a normal game controller.</summary>
/// <param name="parts">The other devices that belong to one.</param>
public sealed class GroupHider(IDeviceHider inner, Func<string, IReadOnlyList<string>> parts) : IDeviceHider
{
    readonly Dictionary<string, IReadOnlyList<string>> hidden = []; // the parts can't be asked for anymore once it is unplugged

    public void Hide(string instanceId)
    {
        List<string> done = [];
        try
        {
            foreach (var id in (string[])[instanceId, .. parts(instanceId)])
            {
                inner.Hide(id);
                done.Add(id);
            }
        }
        catch
        {
            foreach (var id in done) inner.Unhide(id);
            throw;
        }
        hidden[instanceId] = done;
    }

    public void Unhide(string instanceId)
    {
        foreach (var id in hidden.GetValueOrDefault(instanceId) ?? [instanceId]) inner.Unhide(id);
        hidden.Remove(instanceId);
    }
}
