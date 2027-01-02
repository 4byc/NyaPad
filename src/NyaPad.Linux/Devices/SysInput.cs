using System.Globalization;
using NyaPad.Core;

namespace NyaPad.Linux.Devices;

/// <summary>What Linux tells about input devices in its files, without opening them.</summary>
sealed class SysInput(string root = "/sys/class/input")
{
    const string Bluetooth = "0005";

    /// <summary>The controller behind an input device, or null for anything else: also for its touchpad and motion sensor, which are devices of their own.</summary>
    public PadInfo? Pad(string device, uint id)
    {
        if (!HasKey(Text(device, "device/capabilities/key"), Code.BTN_SOUTH)) return null;
        if (PadModel.Name(Hex(device, "device/id/vendor"), Hex(device, "device/id/product")) is not { } name) return null;
        // Light, touchpad and motion are not used on Linux yet
        return new PadInfo(id, name, "/dev/input/" + device, Text(device, "device/id/bustype") == Bluetooth, Touchpads: 0)
        {
            Serial = Text(device, "device/uniq") is { Length: > 0 } serial ? serial : null, HasLight = false, HasMotion = false,
        };
    }

    public (int? Percent, bool Charging) Battery(string device)
    {
        try
        {
            var folder = Path.Combine(root, device, "device/device/power_supply");
            if (!Directory.Exists(folder) || Directory.EnumerateDirectories(folder).FirstOrDefault() is not { } supply) return default;
            int? percent = int.TryParse(Read(Path.Combine(supply, "capacity")), out var p) ? Math.Clamp(p, 0, 100) : null;
            return (percent, Read(Path.Combine(supply, "status")) is "Charging" or "Full");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return default; } // unplugged right now
    }

    /// <param name="keys">Hexadecimal numbers of 64 bits, the highest first.</param>
    public static bool HasKey(string keys, int code)
    {
        var words = keys.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var at = words.Length - 1 - code / 64;
        return at >= 0 && ulong.TryParse(words[at], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var bits) && (bits >> code % 64 & 1) != 0;
    }

    ushort Hex(string device, string file) => ushort.TryParse(Text(device, file), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v) ? v : (ushort)0;
    string Text(string device, string file) => Read(Path.Combine(root, device, file));

    static string Read(string file)
    {
        try { return File.ReadAllText(file).Trim(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return ""; }
    }
}
