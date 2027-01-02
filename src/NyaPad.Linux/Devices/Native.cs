using System.Runtime.InteropServices;

namespace NyaPad.Linux.Devices;

/// <summary>Numbers from linux/input-event-codes.h.</summary>
static class Code
{
    public const ushort EV_SYN = 0, EV_KEY = 1, EV_ABS = 3, EV_FF = 0x15, EV_UINPUT = 0x101;
    public const ushort SYN_DROPPED = 3;
    public const ushort ABS_X = 0, ABS_Y = 1, ABS_Z = 2, ABS_RX = 3, ABS_RY = 4, ABS_RZ = 5, ABS_HAT0X = 0x10, ABS_HAT0Y = 0x11;
    public const ushort BTN_SOUTH = 0x130, BTN_EAST = 0x131, BTN_NORTH = 0x133, BTN_WEST = 0x134, BTN_TL = 0x136, BTN_TR = 0x137,
        BTN_SELECT = 0x13a, BTN_START = 0x13b, BTN_MODE = 0x13c, BTN_THUMBL = 0x13d, BTN_THUMBR = 0x13e;
    public const ushort FF_RUMBLE = 0x50, FF_GAIN = 0x60;
}

/// <summary>The few calls to Linux that .NET has no own way for. The layouts are those of 64-bit Linux.</summary>
static unsafe partial class Native
{
    public const int O_RDWR = 2, O_NONBLOCK = 0x800, O_CLOEXEC = 0x80000;
    public const int EINTR = 4, EAGAIN = 11, EACCES = 13, ENOENT = 2, EPERM = 1;
    public const short POLLIN = 1, POLLERR = 8, POLLHUP = 16;
    public const int CLOCK_MONOTONIC = 1;

    public const uint UI_DEV_SETUP = 0x405c5503, UI_ABS_SETUP = 0x401c5504, UI_DEV_CREATE = 0x5501, UI_DEV_DESTROY = 0x5502,
        UI_SET_EVBIT = 0x40045564, UI_SET_KEYBIT = 0x40045565, UI_SET_ABSBIT = 0x40045567, UI_SET_FFBIT = 0x4004556b,
        UI_BEGIN_FF_UPLOAD = 0xc06855c8, UI_END_FF_UPLOAD = 0x406855c9, UI_BEGIN_FF_ERASE = 0xc00c55ca, UI_END_FF_ERASE = 0x400c55cb,
        EVIOCGRAB = 0x40044590, EVIOCSFF = 0x40304580, EVIOCSCLOCKID = 0x400445a0, EVIOCGABS = 0x80184540, EVIOCGKEY96 = 0x80604518;

    [StructLayout(LayoutKind.Sequential)]
    public struct Event
    {
        public long Seconds, Microseconds;
        public ushort Type, Code;
        public int Value;
        public readonly ulong Ns => (ulong)Seconds * 1_000_000_000 + (ulong)Microseconds * 1000;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct AbsInfo { public int Value, Min, Max, Fuzz, Flat, Resolution; }

    [StructLayout(LayoutKind.Sequential)]
    public struct AbsSetup { public ushort Code; public AbsInfo Info; }

    /// <summary>ff_effect with a rumble in it.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 48)]
    public struct Effect
    {
        [FieldOffset(0)] public ushort Type;
        [FieldOffset(2)] public short Id;
        [FieldOffset(10)] public ushort LengthMs;
        [FieldOffset(16)] public ushort Strong;
        [FieldOffset(18)] public ushort Weak;
    }

    [StructLayout(LayoutKind.Explicit, Size = 104)]
    public struct Upload
    {
        [FieldOffset(0)] public uint Request;
        [FieldOffset(4)] public int Result;
        [FieldOffset(8)] public Effect Effect;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Erase { public uint Request; public int Result; public uint Effect; }

    [StructLayout(LayoutKind.Sequential)]
    public struct Setup
    {
        public ushort Bus, Vendor, Product, Version;
        public fixed byte Name[80];
        public uint MaxEffects;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct PollFd { public int Fd; public short Events, Happened; }

    [LibraryImport("libc", EntryPoint = "open", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    public static partial int Open(string path, int flags);
    [LibraryImport("libc", EntryPoint = "close")]
    public static partial int Close(int fd);
    [LibraryImport("libc", EntryPoint = "read", SetLastError = true)]
    public static partial nint Read(int fd, void* to, nint size);
    [LibraryImport("libc", EntryPoint = "write", SetLastError = true)]
    public static partial nint Write(int fd, void* from, nint size);
    [LibraryImport("libc", EntryPoint = "ioctl", SetLastError = true)]
    public static partial int Ioctl(int fd, nuint request, nint value);
    [LibraryImport("libc", EntryPoint = "poll", SetLastError = true)]
    public static partial int Poll(PollFd* fds, nuint count, int timeoutMs);
    [LibraryImport("libc", EntryPoint = "access", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    public static partial int Access(string path, int mode);

    public static int Error => Marshal.GetLastPInvokeError();
    public static string Message => Marshal.GetPInvokeErrorMessage(Error);

    /// <exception cref="IOException"/>
    public static void Must(int result, string what)
    {
        if (result < 0) throw new IOException($"{what}: {Message}");
    }

    public static bool CanUse(string path) => Access(path, 4 | 2) == 0;
}
