namespace NyaPad.Core;

/// <summary>Reads real controllers. Created, used and disposed on one thread.</summary>
public interface IPadSource : IDisposable
{
    event Action<PadInfo>? Connected;
    event Action<uint>? Disconnected;

    /// <summary>Id, current state, and when the change was seen (same clock as <see cref="NowNs"/>).</summary>
    event Action<uint, PadState, ulong>? StateChanged;

    /// <summary>A controller is there but cannot be used. The text is for the user.</summary>
    event Action<string>? Problem;

    /// <summary>Movement of a controller whose motion sensor is on.</summary>
    event Action<uint, MotionSample>? Moved;

    ulong NowNs { get; }
    void Poll();
    void Rumble(uint id, byte large, byte small);
    int? BatteryPercent(uint id);
    bool IsCharging(uint id);
    void SetLight(uint id, Rgb color);
    void SetMotion(uint id, bool on);
}
