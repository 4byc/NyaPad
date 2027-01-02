using System.Diagnostics;
using NyaPad.Core;

namespace NyaPad.Devices;

/// <summary>Reads controllers in Xbox mode, also those behind their own dongle. They have no light and no touchpad.</summary>
/// <param name="now">The clock for the times of changes.</param>
/// <param name="log">May be called from another thread.</param>
public sealed class XusbPadSource(Func<ulong> now, Action<string>? log = null) : IPadSource
{
    sealed class OpenPad(XusbDevice device, string instanceId)
    {
        public readonly XusbDevice Device = device;
        public readonly string InstanceId = instanceId;
        public PadState? Last;
    }

    static readonly TimeSpan LookAgain = TimeSpan.FromSeconds(2);
    const uint FirstId = 0x8000_0000; // SDL counts from 1

    readonly Dictionary<uint, OpenPad> open = [];
    readonly Dictionary<string, bool> isVirtual = [];
    readonly Stopwatch clock = Stopwatch.StartNew();
    uint nextId = FirstId;
    TimeSpan nextLook;
    Task<List<(string Path, string InstanceId)>>? looking;
    bool failed;

    public event Action<PadInfo>? Connected;
    public event Action<uint>? Disconnected;
    public event Action<uint, PadState, ulong>? StateChanged;
    public event Action<uint>? Ready { add { } remove { } } // they listen right away
    public event Action<string>? Problem { add { } remove { } }
    public event Action<uint, MotionSample>? Moved { add { } remove { } }

    public ulong NowNs => now();

    public void Poll()
    {
        Look();
        foreach (var (id, pad) in open.ToArray())
        {
            if (pad.Device.Read() is not { } state)
            {
                open.Remove(id);
                pad.Device.Dispose();
                Disconnected?.Invoke(id);
                continue;
            }
            if (state == pad.Last) continue;
            pad.Last = state;
            StateChanged?.Invoke(id, state, NowNs);
        }
    }

    // Asking Windows for its devices takes long, so it doesn't happen on this thread
    void Look()
    {
        if (looking == null && clock.Elapsed >= nextLook) looking = Task.Run(Real);
        if (looking is not { IsCompleted: true }) return;
        var found = looking;
        looking = null;
        nextLook = clock.Elapsed + LookAgain;
        if (!found.IsCompletedSuccessfully)
        {
            if (!failed) log?.Invoke($"Looking for Xbox controllers failed: {found.Exception?.InnerException?.Message}");
            failed = true;
            return;
        }
        failed = false;
        foreach (var (path, instanceId) in found.Result)
        {
            if (open.Values.Any(p => p.InstanceId == instanceId) || XusbDevice.Open(path) is not { } device) continue;
            if (device.Read() == null) // a receiver without a controller
            {
                device.Dispose();
                continue;
            }
            var id = nextId++;
            open[id] = new OpenPad(device, instanceId);
            Connected?.Invoke(new PadInfo(id, "Gamepad (Xbox mode)", instanceId, IsBluetooth: false, Touchpads: 0) { HasLight = false, HasMotion = false, MaybeDongle = true });
        }
    }

    List<(string Path, string InstanceId)> Real()
    {
        var all = XusbDevice.Find();
        foreach (var gone in isVirtual.Keys.Except(all.Select(d => d.InstanceId)).ToArray()) isVirtual.Remove(gone);
        return [.. all.Where(d => !(isVirtual.TryGetValue(d.InstanceId, out var known) ? known : isVirtual[d.InstanceId] = XusbDevice.IsVirtual(d.InstanceId)))];
    }

    public void Rumble(uint id, byte large, byte small)
    {
        if (open.TryGetValue(id, out var pad) && !pad.Device.Rumble(large, small)) log?.Invoke("Rumble not sent to the gamepad in Xbox mode");
    }

    public int? BatteryPercent(uint id) => null;
    public bool IsCharging(uint id) => false;
    public void SetLight(uint id, Rgb color) { }
    public bool TurnOff(uint id) => false;
    public void SetMotion(uint id, bool on) { }
    public void SetTriggers(uint id, TriggerSettings triggers) { }

    public void Dispose()
    {
        foreach (var pad in open.Values)
        {
            pad.Device.Rumble(0, 0); // it has no time limit
            pad.Device.Dispose();
        }
        open.Clear();
    }
}
