namespace NyaPad.Core;

/// <summary>A connected controller. Id is only valid while connected; InstanceId is the Windows device id.</summary>
public sealed record PadInfo(uint Id, string Name, string InstanceId, bool IsBluetooth, int Touchpads = 1)
{
    /// <summary>The same over USB and Bluetooth, or null if the controller doesn't tell.</summary>
    public string? Serial { get; init; }
    /// <summary>What it is remembered by.</summary>
    public string Key => Serial ?? InstanceId;
    public bool HasLight { get; init; } = true;
    public bool HasMotion { get; init; } = true;
    public bool HasTouchpad => Touchpads > 0;

    /// <summary>It may be the maker's own wireless dongle: to Windows that looks the same as a cable.</summary>
    public bool MaybeDongle { get; init; }

    /// <summary>The triggers can push back.</summary>
    public bool HasTriggers { get; init; }
}

/// <summary>What games see: a virtual Xbox or PlayStation controller, or the real controller itself.</summary>
public enum OutputMode { Xbox, PlayStation, Native }

/// <summary>The virtual controller that games see.</summary>
public interface IVirtualPad : IDisposable
{
    void Submit(in PadState state);

    /// <summary>Large and small motor strength asked for by the game. May be raised on any thread.</summary>
    event Action<byte, byte>? Rumble;
}

/// <summary>Hides real controllers from games.</summary>
public interface IDeviceHider
{
    void Hide(string instanceId);
    void Unhide(string instanceId);
}
