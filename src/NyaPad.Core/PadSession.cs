namespace NyaPad.Core;

/// <summary>One player: the controller in use, or null while waiting for it to return. Plays is false when the mode has no place left.</summary>
public readonly record struct Player(int Number, uint? Active, bool Plays, PadInfo Pad);

/// <summary>
/// Gives every real controller its own virtual one, or leaves them to games in native mode. A controller that is there twice (paired over Bluetooth
/// and then plugged in) is one player: the first connection is used, the other is a spare.
/// Use from one thread. Only the virtual controllers' rumble may arrive on another.
/// </summary>
public sealed class PadSession(Func<OutputMode, IVirtualPad> createPad, IDeviceHider hider, TimeSpan keepAlive, OutputMode mode = OutputMode.Xbox) : IDisposable
{
    sealed class Slot(int number, PadInfo last)
    {
        const int NoRumble = -1;
        int rumble = NoRumble;

        public int Number = number;
        public PadInfo Last = last;
        public List<PadInfo> Connected = [];
        public IVirtualPad? Virtual;
        public TimeSpan LostAt;

        public bool Is(PadInfo pad) => Last.InstanceId == pad.InstanceId || (pad.Serial != null && Last.Serial == pad.Serial);

        public void Create(Func<IVirtualPad> create)
        {
            Virtual = create();
            Virtual.Rumble += Queue;
        }

        public void Remove()
        {
            if (Virtual == null) return;
            Virtual.Rumble -= Queue;
            Virtual.Dispose();
            Virtual = null;
            TakeRumble(); // its game is gone
        }

        public (byte Large, byte Small)? TakeRumble() =>
            Interlocked.Exchange(ref rumble, NoRumble) is var r && r != NoRumble ? ((byte)(r >> 8), (byte)r) : null;

        void Queue(byte large, byte small) => Interlocked.Exchange(ref rumble, large << 8 | small);
    }

    readonly List<Slot> slots = []; // by number
    readonly List<string> hidden = [];

    /// <summary>How many virtual controllers games can use. Windows has four places for Xbox controllers.</summary>
    public static int Limit(OutputMode mode) => mode switch { OutputMode.Xbox => 4, OutputMode.PlayStation => 8, _ => int.MaxValue };

    /// <summary>The first player that is connected. Only this one moves the mouse.</summary>
    public uint? ActiveId => slots.Find(s => s.Connected.Count > 0)?.Connected[0].Id;
    public OutputMode Mode { get; private set; } = mode;
    public bool HasVirtualPad => slots.Exists(s => s.Virtual != null);

    public IEnumerable<Player> Players =>
        slots.Select(s => new Player(s.Number, s.Connected.Count > 0 ? s.Connected[0].Id : null, s.Number <= Limit(Mode), s.Last));

    /// <summary>Controller id, large motor, small motor. Raised from <see cref="Tick"/>.</summary>
    public event Action<uint, byte, byte>? RumbleRequested;

    IEnumerable<PadInfo> Connected => slots.SelectMany(s => s.Connected);

    /// <summary>Whether this connection is the one its player uses.</summary>
    public bool IsActive(uint id) => slots.Exists(s => s.Connected.Count > 0 && s.Connected[0].Id == id);

    /// <summary>Changes what games see. When hiding or showing the real controllers fails, the old mode stays.</summary>
    /// <exception cref="HideFailedException"/>
    public void SetMode(OutputMode next)
    {
        if (next == Mode) return;
        if (Mode == OutputMode.Native) HideConnected();
        foreach (var s in slots) s.Remove(); // before the real ones show: a game must never see both
        if (next == OutputMode.Native) ShowHidden();
        Mode = next;
        EnsureVirtualPads();
    }

    void HideConnected()
    {
        try
        {
            foreach (var pad in Connected) Hide(pad.InstanceId);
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
            foreach (var pad in Connected) Hide(pad.InstanceId);
            EnsureVirtualPads();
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

    // In the order of the players, because games number controllers in the order they appear
    void EnsureVirtualPads()
    {
        if (Mode == OutputMode.Native) return;
        foreach (var s in slots)
            if (s.Virtual == null && s.Connected.Count > 0 && s.Number <= Limit(Mode)) s.Create(() => createPad(Mode));
    }

    public void OnConnected(PadInfo pad)
    {
        // Hide first: a game must never see the real and the virtual controller at the same time.
        if (Mode != OutputMode.Native) Hide(pad.InstanceId);
        // Its own number, or with nobody left to play the one that is waiting: the battery ran out and another controller takes over
        var slot = slots.Find(s => s.Is(pad)) ?? (Connected.Any() ? null : slots.FirstOrDefault());
        if (slot == null) slots.Insert(slots.Count(s => s.Number < FreeNumber()), slot = new Slot(FreeNumber(), pad));
        slot.Connected.Add(pad);
        slot.Last = slot.Connected[0];
        EnsureVirtualPads();
    }

    int FreeNumber() => Enumerable.Range(1, slots.Count + 1).First(n => !slots.Exists(s => s.Number == n));

    public void OnState(uint id, in PadState s)
    {
        foreach (var slot in slots)
            if (slot.Connected.Count > 0 && slot.Connected[0].Id == id) slot.Virtual?.Submit(s);
    }

    public void OnDisconnected(uint id, TimeSpan now)
    {
        if (slots.Find(s => s.Connected.Exists(p => p.Id == id)) is not { } slot) return;
        var wasActive = slot.Connected[0].Id == id;
        slot.Connected.RemoveAll(p => p.Id == id);
        if (!wasActive) return;
        if (slot.Connected.Count > 0) slot.Last = slot.Connected[0];
        slot.Virtual?.Submit(default);
        slot.LostAt = now;
    }

    public void Tick(TimeSpan now)
    {
        foreach (var s in slots)
            if (s.TakeRumble() is var (large, small) && s.Connected.Count > 0) RumbleRequested?.Invoke(s.Connected[0].Id, large, small);

        foreach (var s in slots.Where(s => s.Connected.Count == 0 && now - s.LostAt >= keepAlive).ToArray())
        {
            s.Remove();
            slots.Remove(s);
            MoveUp();
        }
    }

    /// <summary>Gives a player the number of another one, who gets this one. The virtual controllers stay, so the game notices nothing but the swap.</summary>
    public bool Swap(int number, int other)
    {
        if (number == other || slots.Find(s => s.Number == number) is not { } a || slots.Find(s => s.Number == other) is not { } b) return false;
        foreach (var s in (Slot[])[a, b])
        {
            s.Virtual?.Submit(default); // a held button must not stay pressed for the other player
            s.TakeRumble();
        }
        (a.Connected, b.Connected) = (b.Connected, a.Connected);
        (a.Last, b.Last) = (b.Last, a.Last);
        (a.LostAt, b.LostAt) = (b.LostAt, a.LostAt);
        EnsureVirtualPads();
        return true;
    }

    // A controller that had no place gets the one that is free now
    void MoveUp()
    {
        if (slots.Find(s => s.Number > Limit(Mode)) is not { } next || FreeNumber() is var free && free > Limit(Mode)) return;
        next.Number = free;
        slots.Sort((a, b) => a.Number.CompareTo(b.Number));
        EnsureVirtualPads();
    }

    public void Dispose()
    {
        List<Exception> padErrors = [], errors = [];
        foreach (var s in slots)
        {
            try { s.Remove(); }
            catch (Exception e) { padErrors.Add(e); } // the real controllers must come back whatever happens here
        }
        slots.Clear();
        foreach (var instanceId in hidden)
        {
            try { hider.Unhide(instanceId); }
            catch (Exception e) { errors.Add(e); }
        }
        hidden.Clear();
        if (errors.Count > 0) throw new RestoreFailedException([.. padErrors, .. errors]);
        if (padErrors.Count > 0) throw new AggregateException(padErrors);
    }
}
