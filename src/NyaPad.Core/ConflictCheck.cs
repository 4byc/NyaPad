namespace NyaPad.Core;

/// <summary>Programs that also read controllers and can cause double input.</summary>
public static class ConflictCheck
{
    static readonly Dictionary<string, string> Known = new(StringComparer.OrdinalIgnoreCase)
    {
        ["DS4Windows"] = "DS4Windows",
        ["DSX"] = "DSX",
        ["DualSenseX"] = "DSX",
        ["steam"] = "Steam (Steam Input)",
    };

    public static IReadOnlyList<string> Find(IEnumerable<string> processNames) =>
        [.. processNames.Select(p => Known.GetValueOrDefault(p)).OfType<string>().Distinct()];
}
