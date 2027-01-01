namespace NyaPad.Core;

public static class BluetoothReport
{
    /// <summary>
    /// Whether a report of a PlayStation controller over Bluetooth has everything. Until a controller is asked for more, it
    /// sends short reports (number 1) with the buttons and sticks, but no touches, motion or battery.
    /// </summary>
    public static bool IsFull(byte id) => id is >= 0x11 and <= 0x19 or 0x31; // DualShock 4, DualSense
}
