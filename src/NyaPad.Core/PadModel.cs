namespace NyaPad.Core;

/// <summary>The controllers NyaPad handles, by the numbers they report.</summary>
public static class PadModel
{
    const ushort Sony = 0x054C;

    /// <summary>The name to show, or null for a controller NyaPad leaves alone.</summary>
    public static string? Name(ushort vendor, ushort product) => (vendor, product) switch
    {
        (Sony, 0x05C4 or 0x09CC or 0x0BA0) => "DualShock 4", // v1, v2, USB wireless adapter
        (Sony, 0x0CE6) => "DualSense",
        (Sony, 0x0DF2) => "DualSense Edge",
        _ => null,
    };

    /// <summary>Sony's own wireless dongle for the DualShock 4.</summary>
    public static bool IsDongle(ushort vendor, ushort product) => (vendor, product) == (Sony, 0x0BA0);

    /// <summary>Whether SDL can be used for another maker's gamepad. Those in Xbox mode have their own source, because SDL doesn't tell which device they are. Steam's are virtual.</summary>
    public static bool CanUse(ushort vendor, string path) => vendor is not (Microsoft or Valve) && path.StartsWith(@"\\?\hid#", StringComparison.OrdinalIgnoreCase) && !path.Contains("&ig_", StringComparison.OrdinalIgnoreCase);

    const ushort Microsoft = 0x045E, Valve = 0x28DE;
}
