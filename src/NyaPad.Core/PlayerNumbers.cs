namespace NyaPad.Core;

/// <summary>Remembers which player a controller is, by <see cref="PadInfo.Key"/>.</summary>
public static class PlayerNumbers
{
    /// <summary>What is known after the user chose: everyone who plays has the number they have now, and nobody else has one of these.</summary>
    public static IReadOnlyDictionary<string, int> Remember(IReadOnlyDictionary<string, int> known, IEnumerable<Player> players)
    {
        var now = players.ToDictionary(p => p.Pad.Key, p => p.Number);
        foreach (var (key, number) in known)
            if (!now.ContainsValue(number)) now.TryAdd(key, number);
        return now;
    }
}
