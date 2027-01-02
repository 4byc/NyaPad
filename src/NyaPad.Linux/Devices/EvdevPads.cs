using System.Diagnostics;
using NyaPad.Core;
using static NyaPad.Linux.Devices.Native;

namespace NyaPad.Linux.Devices;

/// <summary>
/// Reads PlayStation controllers through the driver that is part of Linux. Hiding one means taking it for NyaPad alone:
/// other programs then get nothing from it, and Linux gives it back by itself when NyaPad ends, even after a crash.
/// </summary>
sealed unsafe class EvdevPads(Action<string>? log = null, string folder = "/dev/input", SysInput? sys = null) : IPadSource, IDeviceHider
{
    static readonly long ScanEvery = Stopwatch.Frequency / 2;
    const int GiveUpAfter = 6; // scans; the permission for a new device comes a moment after the device

    sealed class OpenPad(PadInfo pad, string device, int fd)
    {
        public readonly PadInfo Pad = pad;
        public readonly string Device = device;
        public readonly int Fd = fd;
        public readonly EvdevState State = new();
        public short Effect = -1;
        public bool Lost, Dropped;
    }

    readonly SysInput sys = sys ?? new SysInput();
    readonly Dictionary<uint, OpenPad> open = [];
    readonly Dictionary<string, int> tries = []; // devices that are not ours: int.MaxValue; not allowed yet: how often it was tried
    uint lastId;
    long nextScan;

    public event Action<PadInfo>? Connected;
    public event Action<uint>? Disconnected;
    public event Action<uint, PadState, ulong>? StateChanged;
    public event Action<string>? Problem;
#pragma warning disable CS0067 // these come with the light and the motion sensor
    public event Action<uint>? Ready;
    public event Action<uint, MotionSample>? Moved;
#pragma warning restore CS0067

    // The same clock as the times in the events: both are CLOCK_MONOTONIC
    public ulong NowNs => (ulong)(Stopwatch.GetTimestamp() * (1_000_000_000.0 / Stopwatch.Frequency));

    public void Poll()
    {
        if (Stopwatch.GetTimestamp() >= nextScan)
        {
            nextScan = Stopwatch.GetTimestamp() + ScanEvery;
            Scan();
        }
        foreach (var pad in open.Values.ToArray())
        {
            if (!pad.Lost) Receive(pad);
            if (!pad.Lost) continue;
            open.Remove(pad.Pad.Id);
            Close(pad.Fd);
            Disconnected?.Invoke(pad.Pad.Id);
        }
    }

    void Scan()
    {
        HashSet<string> there;
        try { there = [.. Directory.EnumerateFileSystemEntries(folder, "event*").Select(f => Path.GetFileName(f))]; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { there = []; } // no input device at all
        foreach (var gone in tries.Keys.Where(d => !there.Contains(d)).ToArray()) tries.Remove(gone);
        foreach (var device in there)
        {
            if (tries.GetValueOrDefault(device) > GiveUpAfter || open.Values.Any(p => p.Device == device)) continue;
            if (sys.Pad(device, lastId + 1) is { } pad) Open(device, pad);
            else tries[device] = tries.GetValueOrDefault(device) + 1; // its files may not be complete yet
        }
    }

    void Open(string device, PadInfo pad)
    {
        var fd = Native.Open(pad.InstanceId, O_RDWR | O_NONBLOCK | O_CLOEXEC);
        if (fd < 0)
        {
            var (error, message) = (Error, Message);
            var tried = tries[device] = tries.GetValueOrDefault(device) + 1;
            if (tried != GiveUpAfter + 1) return;
            log?.Invoke($"{pad.InstanceId}: {message}");
            Problem?.Invoke(error == EACCES
                ? L.T($"Linux doesn't let NyaPad read your {pad.Name}. Unplug it, plug it in again, and check that you are logged in at this PC itself.", $"Linux tidak mengizinkan NyaPad membaca {pad.Name}. Cabut lalu colok lagi, dan pastikan kamu login langsung di PC ini.")
                : L.T($"{pad.Name} can't be opened: {message}", $"{pad.Name} tidak bisa dibuka: {message}"));
            return;
        }
        lastId++;
        var clock = CLOCK_MONOTONIC;
        Ioctl(fd, EVIOCSCLOCKID, (nint)(&clock));
        var p = open[pad.Id] = new OpenPad(pad, device, fd);
        ReadAll(p);
        Connected?.Invoke(pad);
        StateChanged?.Invoke(pad.Id, p.State.State, NowNs);
    }

    // What is pressed right now, for the start and after Linux had to drop events
    static void ReadAll(OpenPad p)
    {
        foreach (var axis in EvdevState.Axes)
        {
            AbsInfo info;
            if (Ioctl(p.Fd, EVIOCGABS + axis, (nint)(&info)) < 0) continue;
            p.State.SetRange(axis, info.Min, info.Max);
            p.State.Apply(Code.EV_ABS, axis, info.Value);
        }
        var keys = stackalloc byte[96];
        if (Ioctl(p.Fd, EVIOCGKEY96, (nint)keys) < 0) return;
        foreach (var (code, _) in EvdevState.Keys) p.State.Apply(Code.EV_KEY, code, keys[code / 8] >> code % 8 & 1);
    }

    void Receive(OpenPad p)
    {
        const int Max = 64;
        var events = stackalloc Event[Max];
        while (true)
        {
            var size = Read(p.Fd, events, Max * sizeof(Event));
            if (size < 0 && Error == EINTR) continue;
            if (size < 0 && Error == EAGAIN) return;
            if (size <= 0)
            {
                p.Lost = true;
                return;
            }
            for (var i = 0; i < size / sizeof(Event); i++)
            {
                var e = events[i];
                if (e.Type != Code.EV_SYN)
                {
                    if (!p.Dropped) p.State.Apply(e.Type, e.Code, e.Value);
                    continue;
                }
                if (e.Code == Code.SYN_DROPPED)
                {
                    p.Dropped = true;
                    continue;
                }
                if (e.Code != 0) continue;
                if (p.Dropped) ReadAll(p);
                p.Dropped = false;
                StateChanged?.Invoke(p.Pad.Id, p.State.State, e.Ns);
            }
            if (size < Max * sizeof(Event)) return;
        }
    }

    public void Hide(string instanceId) => Grab(instanceId, 1);
    public void Unhide(string instanceId) => Grab(instanceId, 0);

    void Grab(string instanceId, int on)
    {
        // One that was unplugged is not held by anybody anymore
        if (open.Values.FirstOrDefault(p => p.Pad.InstanceId == instanceId) is not { Lost: false } p) return;
        if (Ioctl(p.Fd, EVIOCGRAB, on) < 0 && on == 1) throw new IOException($"{instanceId} is held by another program: {Message}");
    }

    public void Rumble(uint id, byte large, byte small)
    {
        if (!open.TryGetValue(id, out var p) || p.Lost) return;
        var effect = new Effect { Type = Code.FF_RUMBLE, Id = p.Effect, Strong = (ushort)(large * 257), Weak = (ushort)(small * 257) };
        if (Ioctl(p.Fd, EVIOCSFF, (nint)(&effect)) < 0)
        {
            log?.Invoke($"Rumble not sent: {Message}");
            return;
        }
        p.Effect = effect.Id;
        var play = new Event { Type = Code.EV_FF, Code = (ushort)effect.Id, Value = (large | small) != 0 ? 1 : 0 };
        if (Write(p.Fd, &play, sizeof(Event)) < 0) log?.Invoke($"Rumble not played: {Message}");
    }

    public int? BatteryPercent(uint id) => open.TryGetValue(id, out var p) ? sys.Battery(p.Device).Percent : null;
    public bool IsCharging(uint id) => open.TryGetValue(id, out var p) && sys.Battery(p.Device).Charging;

    // Not on Linux yet
    public void SetLight(uint id, Rgb color) { }
    public bool TurnOff(uint id) => false;
    public void SetMotion(uint id, bool on) { }
    public void SetTriggers(uint id, TriggerSettings triggers) { }

    public void Dispose()
    {
        foreach (var p in open.Values) Close(p.Fd);
        open.Clear();
    }
}
