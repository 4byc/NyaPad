namespace NyaPad.Core;

/// <summary>Decides when to say that the battery is low: once when it gets low and once more when it is almost empty.</summary>
public sealed class BatteryAlert
{
    const int AlmostEmpty = 5, FullEnough = 20; // above this, the next low battery is new
    static readonly TimeSpan Sure = TimeSpan.FromSeconds(10); // right after connecting, a controller may report nonsense

    readonly Dictionary<string, int> told = []; // the last level said, per controller
    (string Pad, int Level, TimeSpan Since)? waiting;

    /// <summary>The text to show now, or null.</summary>
    /// <param name="now">From any clock that only goes forward.</param>
    public string? Next(EngineStatus s, TimeSpan now)
    {
        if (s is not { Pad: { } pad, Battery: { } battery })
        {
            waiting = null;
            return null;
        }
        if (s.Charging || battery > FullEnough) told.Remove(pad.InstanceId);
        var level = battery <= AlmostEmpty ? AlmostEmpty : NyaMood.LowBattery;
        if (s.Charging || battery > NyaMood.LowBattery || told.GetValueOrDefault(pad.InstanceId, int.MaxValue) <= level)
        {
            waiting = null;
            return null;
        }
        if (waiting is not { } w || w.Pad != pad.InstanceId || w.Level != level) waiting = w = (pad.InstanceId, level, now);
        if (now - w.Since < Sure) return null;
        (told[pad.InstanceId], waiting) = (level, null);
        return level == AlmostEmpty
            ? L.T($"{pad.Name} is almost empty ({battery}%). Plug it in now.", $"{pad.Name} hampir habis ({battery}%). Colok sekarang, yuk.")
            : L.T($"{pad.Name} has {battery}% battery left. Time to plug it in.", $"Baterai {pad.Name} tinggal {battery}%. Waktunya dicas.");
    }
}

/// <summary>The same for every connected controller. With several, the text says which player.</summary>
public sealed class BatteryAlerts
{
    readonly Dictionary<string, BatteryAlert> alerts = [];

    public IReadOnlyList<string> Next(EngineStatus s, TimeSpan now)
    {
        var connected = s.Players.Where(p => p.Connected).ToDictionary(p => p.Pad.InstanceId);
        foreach (var id in connected.Keys) alerts.TryAdd(id, new BatteryAlert());
        List<string> texts = [];
        foreach (var (id, alert) in alerts)
        {
            var one = connected.TryGetValue(id, out var p)
                ? s with { Pad = connected.Count > 1 ? p.Pad with { Name = $"P{p.Number} {p.Pad.Name}" } : p.Pad, Battery = p.Battery, Charging = p.Charging }
                : s with { Pad = null };
            if (alert.Next(one, now) is { } text) texts.Add(text);
        }
        return texts;
    }
}
