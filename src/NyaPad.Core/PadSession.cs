namespace NyaPad.Core;

/// <summary>
/// Connects real controllers to one virtual controller, or leaves them to games in native mode. The first controller is the active one; others wait as
/// spares (the same controller shows up twice when it is paired over Bluetooth and then plugged in).
/// Use from one thread. Only the virtual controller's rumble may arrive on another.
/// </summary>
public sealed class PadSession(Func<OutputMode, IVirtualPad> createPad, IDeviceHider hider, TimeSpan keepAlive, OutputMode mode = OutputMode.Xbox) : IDisposable
{
    const int NoRumble = -1;

    readonly List<PadInfo> connected = [];
    readonly List<string> hidden = [];
    IVirtualPad? virtualPad;
    TimeSpan lostAt;
    int pendingRumble = NoRumble;

    public uint? ActiveId => connected.Count > 0 ? connected[0].Id : null;
    public OutputMode Mode { get; private set; } = mode;
    public bool HasVirtualPad => virtualPad != null;

    /// <summary>Controller id, large motor, small motor. Raised from <see cref="Tick"/>.</summary>
    public event Action<uint, byte, byte>? RumbleRequested;

    /// <summary>Changes what games see. When hiding or showing the real controllers fails, the old mode stays.</summary>
    /// <exception cref="HideFailedException"/>
    public void SetMode(OutputMode next)
    {
        if (next == Mode) return;
        if (Mode == OutputMode.Native) HideConnected();
        RemoveVirtualPad(); // before the real ones show: a game must never see both
        if (next == OutputMode.Native) ShowHidden();
        Mode = next;
        if (connected.Count > 0) EnsureVirtualPad();
    }

    void HideConnected()
    {
        try
        {
            foreach (var pad in connected) Hide(pad.InstanceId);
        }
        catch (Exception e)
        {
            foreach (var id in hidden.ToArray()) Show(id);
            throw new HideFailedException(e.Message, e);
        }
    }

    void ShowHidden()
    {
        try
        {
            foreach (var id in hidden.ToArray()) Show(id);
        }
        catch (Exception e)
        {
            foreach (var pad in connected) Hide(pad.InstanceId);
            if (connected.Count > 0) EnsureVirtualPad();
            throw new HideFailedException(e.Message, e);
        }
    }

    void Hide(string instanceId)
    {
        if (hidden.Contains(instanceId)) return;
        hider.Hide(instanceId);
        hidden.Add(instanceId);
    }

    void Show(string instanceId)
    {
        hider.Unhide(instanceId);
        hidden.Remove(instanceId);
    }

    void EnsureVirtualPad()
    {
        if (virtualPad != null || Mode == OutputMode.Native) return;
        virtualPad = createPad(Mode);
        virtualPad.Rumble += QueueRumble;
    }

    public void OnConnected(PadInfo pad)
    {
        // Hide first: a game must never see the real and the virtual controller at the same time.
        if (Mode != OutputMode.Native) Hide(pad.InstanceId);
        EnsureVirtualPad();
        connected.Add(pad);
    }

    public void OnState(uint id, in PadState s)
    {
        if (id == ActiveId) virtualPad?.Submit(s);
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
        Interlocked.Exchange(ref pendingRumble, NoRumble); // its game is gone
    }
}
