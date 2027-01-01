using System.Globalization;

namespace NyaPad.Core;

public static class BluetoothAddress
{
    /// <summary>The address in a controller's serial number ("a4-ae-12-01-02-ff"), or null.</summary>
    public static ulong? Parse(string? serial)
    {
        var digits = (serial ?? "").Replace("-", "").Replace(":", "");
        return digits.Length == 12 && ulong.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var address) && address != 0 ? address : null;
    }
}
