namespace NyaPad.Core;

/// <summary>A connected controller. Id is only valid while connected; InstanceId is the Windows device id.</summary>
public sealed record PadInfo(uint Id, string Name, string InstanceId, bool IsBluetooth);

/// <summary>The virtual controller that games see.</summary>
public interface IVirtualPad : IDisposable
{
    void Submit(in XboxState state);

    /// <summary>Large and small motor strength asked for by the game. May be raised on any thread.</summary>
    event Action<byte, byte>? Rumble;
}

/// <summary>Hides real controllers from games.</summary>
public interface IDeviceHider
{
    void Hide(string instanceId);
    void Unhide(string instanceId);
}
