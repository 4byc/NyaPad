namespace NyaPad.Core;

/// <summary>
/// Connects real controllers to one virtual Xbox controller. The first controller is the active one; others wait as
/// spares (the same DS4 shows up twice when it is paired over Bluetooth and then plugged in).
/// Use from one thread. Only the virtual controller's rumble may arrive on another.
/// </summary>
public sealed class PadSession(Func<IVirtualPad> createPad, IDeviceHider hider, TimeSpan keepAlive) : IDisposable
{
    const int NoRumble = -1;

    readonly List<PadInfo> connected = [];
    readonly List<string> hidden = [];
    IVirtualPad? virtualPad;
    TimeSpan lostAt;
    int pendingRumble = NoRumble;

    public uint? ActiveId => connected.Count > 0 ? connected[0].Id : null;
    public bool HasVirtualPad => virtualPad != null;

    /// <summary>Controller id, large motor, small motor. Raised from <see cref="Tick"/>.</summary>
    public event Action<uint, byte, byte>? RumbleRequested;

    public void OnConnected(PadInfo pad)
    {
        // Hide first: a game must never see the real and the virtual controller at the same time.
        if (!hidden.Contains(pad.InstanceId))
        {
            hider.Hide(pad.InstanceId);
            hidden.Add(pad.InstanceId);
        }
        if (virtualPad == null)
        {
            virtualPad = createPad();
            virtualPad.Rumble += QueueRumble;
        }
        connected.Add(pad);
    }

    public void OnState(uint id, in PadState s)
    {
        if (id == ActiveId) virtualPad?.Submit(XboxMapper.Map(s));
    }

    public void OnDisconnected(uint id, TimeSpan now)
    {
        var wasActive = id == ActiveId;
        connected.RemoveAll(p => p.Id == id);
        if (!wasActive) return;
        virtualPad?.Submit(default);
        lostAt = now;
    }

    public void Tick(TimeSpan now)
    {
        var rumble = Interlocked.Exchange(ref pendingRumble, NoRumble);
        if (rumble != NoRumble && ActiveId is { } id)
            RumbleRequested?.Invoke(id, (byte)(rumble >> 8), (byte)rumble);

        if (ActiveId == null && now - lostAt >= keepAlive) RemoveVirtualPad();
    }

    public void Dispose()
    {
        Exception? padError = null;
        List<Exception> errors = [];
        try { RemoveVirtualPad(); }
        catch (Exception e) { padError = e; } // the real controllers must come back whatever happens here
        foreach (var instanceId in hidden)
        {
            try { hider.Unhide(instanceId); }
            catch (Exception e) { errors.Add(e); }
        }
        hidden.Clear();
        if (errors.Count > 0) throw new RestoreFailedException(padError == null ? errors : [padError, .. errors]);
        if (padError != null) throw new AggregateException(padError);
    }

    void QueueRumble(byte large, byte small) => Interlocked.Exchange(ref pendingRumble, large << 8 | small);

    void RemoveVirtualPad()
    {
        if (virtualPad == null) return;
        virtualPad.Rumble -= QueueRumble;
        virtualPad.Dispose();
        virtualPad = null;
    }
}
