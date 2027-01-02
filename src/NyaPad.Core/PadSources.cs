namespace NyaPad.Core;

/// <summary>Several ways to read controllers as one. The first one has the clock. The ids must not overlap.</summary>
public sealed class PadSources : IPadSource
{
    readonly IPadSource[] all;
    readonly Dictionary<uint, IPadSource> owner = [];

    public event Action<PadInfo>? Connected;
    public event Action<uint>? Disconnected;
    public event Action<uint, PadState, ulong>? StateChanged;
    public event Action<uint>? Ready;
    public event Action<string>? Problem;
    public event Action<uint, MotionSample>? Moved;

    public PadSources(params IPadSource[] sources)
    {
        all = sources;
        foreach (var s in all)
        {
            s.Connected += pad =>
            {
                owner[pad.Id] = s;
                Connected?.Invoke(pad);
            };
            s.Disconnected += id =>
            {
                owner.Remove(id);
                Disconnected?.Invoke(id);
            };
            s.StateChanged += (id, state, at) => StateChanged?.Invoke(id, state, at);
            s.Ready += id => Ready?.Invoke(id);
            s.Problem += text => Problem?.Invoke(text);
            s.Moved += (id, motion) => Moved?.Invoke(id, motion);
        }
    }

    public ulong NowNs => all[0].NowNs;

    public void Poll()
    {
        foreach (var s in all) s.Poll();
    }

    public void Rumble(uint id, byte large, byte small) => owner.GetValueOrDefault(id)?.Rumble(id, large, small);
    public int? BatteryPercent(uint id) => owner.GetValueOrDefault(id)?.BatteryPercent(id);
    public bool IsCharging(uint id) => owner.GetValueOrDefault(id)?.IsCharging(id) ?? false;
    public void SetLight(uint id, Rgb color) => owner.GetValueOrDefault(id)?.SetLight(id, color);
    public bool TurnOff(uint id) => owner.GetValueOrDefault(id)?.TurnOff(id) ?? false;
    public void SetMotion(uint id, bool on) => owner.GetValueOrDefault(id)?.SetMotion(id, on);
    public void SetTriggers(uint id, TriggerSettings triggers) => owner.GetValueOrDefault(id)?.SetTriggers(id, triggers);

    public void Dispose()
    {
        foreach (var s in all.Reverse()) s.Dispose();
    }
}
