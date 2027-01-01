namespace NyaPad.Core;

public static class DevicePath
{
    /// <summary>
    /// Turns a HID interface path (\\?\hid#DEVICE#INSTANCE#{interface guid}), as SDL reports it, into the device
    /// instance id (HID\DEVICE\INSTANCE) that HidHide works with.
    /// </summary>
    public static string ToInstanceId(string interfacePath)
    {
        const string prefix = @"\\?\";
        var parts = interfacePath.StartsWith(prefix, StringComparison.Ordinal) ? interfacePath[prefix.Length..].Split('#') : [];
        if (parts.Length != 4 || !parts[0].Equals("hid", StringComparison.OrdinalIgnoreCase))
            throw new FormatException($"Not a HID interface path: '{interfacePath}'");
        return string.Join('\\', parts[..3]).ToUpperInvariant();
    }
}
