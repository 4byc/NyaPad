using System.Runtime.InteropServices;

namespace NyaPad.Devices;

/// <summary>Ends the Bluetooth connection of one device, which makes a controller switch itself off. It stays paired.</summary>
static class BluetoothLink
{
    const uint DisconnectDevice = 0x41000C; // IOCTL_BTH_DISCONNECT_DEVICE

    public static bool Disconnect(ulong address)
    {
        var query = new RadioQuery { Size = Marshal.SizeOf<RadioQuery>() };
        var find = BluetoothFindFirstRadio(ref query, out var radio);
        if (find == 0) return false;
        try
        {
            do
            {
                try
                {
                    if (DeviceIoControl(radio, DisconnectDevice, ref address, sizeof(ulong), 0, 0, out _, 0)) return true;
                }
                finally { CloseHandle(radio); }
            }
            while (BluetoothFindNextRadio(find, out radio));
            return false;
        }
        finally { BluetoothFindRadioClose(find); }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct RadioQuery { public int Size; }

    [DllImport("bthprops.cpl", SetLastError = true), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    static extern nint BluetoothFindFirstRadio(ref RadioQuery query, out nint radio);

    [DllImport("bthprops.cpl", SetLastError = true), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool BluetoothFindNextRadio(nint find, out nint radio);

    [DllImport("bthprops.cpl", SetLastError = true), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool BluetoothFindRadioClose(nint find);

    [DllImport("kernel32.dll", SetLastError = true), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool DeviceIoControl(nint device, uint code, ref ulong input, int inputSize, nint output, int outputSize, out int returned, nint overlapped);

    [DllImport("kernel32.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool CloseHandle(nint handle);
}
