namespace NyaPad.Core;

public enum TriggerMode { Normal, Heavy, Gun, Vibration }

/// <summary>How the triggers of a DualSense feel. Strength is for both, 1 to 100.</summary>
public sealed record TriggerSettings
{
    public TriggerMode Left { get; init; }
    public TriggerMode Right { get; init; }
    public int Strength { get; init; } = 60;

    public static readonly TriggerSettings Off = new();
}

public static class TriggerEffect
{
    /// <summary>The part for one trigger in a DualSense output report: what it does, then numbers for that.</summary>
    public static byte[] Bytes(TriggerMode mode, int strength)
    {
        var force = (byte)(Math.Clamp(strength, 1, 100) * 255 / 100);
        byte[] effect = mode switch
        {
            TriggerMode.Heavy => [0x01, 0, force], // the same resistance all the way
            TriggerMode.Gun => [0x02, 60, 110, force], // resists between two points and then lets go
            TriggerMode.Vibration => [0x06, 15, (byte)(force / 4), 60], // times per second, strength (up to 63), from where
            _ => [0x05], // loose
        };
        Array.Resize(ref effect, 11);
        return effect;
    }

    /// <summary>A DualSense output report (without its number) that only changes the triggers.</summary>
    public static byte[] Report(TriggerSettings t)
    {
        var report = new byte[47];
        report[0] = 0x04 | 0x08; // the right and the left trigger; rumble and light stay as they are
        Bytes(t.Right, t.Strength).CopyTo(report, 10);
        Bytes(t.Left, t.Strength).CopyTo(report, 21);
        return report;
    }
}
