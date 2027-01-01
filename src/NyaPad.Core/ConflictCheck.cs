namespace NyaPad.Core;

/// <summary>Programs that also read controllers and can cause double input.</summary>
public static class ConflictCheck
{
    /// <summary>Running on most PCs and harmless unless Steam Input is on for the game, so only setup mentions it.</summary>
    public const string Steam = "Steam (Steam Input)";

    static readonly Dictionary<string, string> Known = new(StringComparer.OrdinalIgnoreCase)
    {
        ["DS4Windows"] = "DS4Windows",
        ["DSX"] = "DSX",
        ["DualSenseX"] = "DSX",
        ["steam"] = Steam,
    };

    public static IReadOnlyList<string> Find(IEnumerable<string> processNames) =>
        [.. processNames.Select(p => Known.GetValueOrDefault(p)).OfType<string>().Distinct()];
}
