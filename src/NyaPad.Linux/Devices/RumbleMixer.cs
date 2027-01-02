namespace NyaPad.Linux.Devices;

/// <summary>Games store rumble effects in the controller and play them by number. This keeps them and tells what should be felt now.</summary>
sealed class RumbleMixer
{
    sealed record Stored(ushort Strong, ushort Weak, TimeSpan Length, TimeSpan? Since = null);

    readonly Dictionary<int, Stored> effects = [];

    /// <summary>The game's strength for everything, 0 to 0xFFFF.</summary>
    public int Gain { get; set; } = 0xFFFF;

    /// <param name="length">Zero is until the game stops it.</param>
    public void Upload(int id, ushort strong, ushort weak, TimeSpan length) => effects[id] = new Stored(strong, weak, length, effects.GetValueOrDefault(id)?.Since);

    public void Play(int id, int times, TimeSpan now)
    {
        if (effects.TryGetValue(id, out var e)) effects[id] = e with { Since = times > 0 ? now : null };
    }

    public void Erase(int id) => effects.Remove(id);

    public (byte Large, byte Small) At(TimeSpan now)
    {
        int strong = 0, weak = 0;
        foreach (var e in effects.Values)
        {
            if (e.Since is not { } since || e.Length > TimeSpan.Zero && now - since >= e.Length) continue;
            (strong, weak) = (Math.Max(strong, e.Strong), Math.Max(weak, e.Weak));
        }
        return (Byte(strong), Byte(weak));
    }

    byte Byte(int value) => (byte)((long)value * Gain / 0xFFFF >> 8);
}
