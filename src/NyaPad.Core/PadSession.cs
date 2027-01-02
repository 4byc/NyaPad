namespace NyaPad.Core;

/// <summary>One player: the controller in use, or null while waiting for it to return. Plays is false when the mode has no place left.</summary>
public readonly record struct Player(int Number, uint? Active, bool Plays, PadInfo Pad, OutputMode Mode);

/// <summary>
/// Gives every real controller its own virtual one, or leaves it to games in native mode. Every player can have another mode. A controller that is there twice (paired over Bluetooth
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
    IReadOnlyDictionary<int, OutputMode> own = new Dictionary<int, OutputMode>();

    /// <summary>How many virtual controllers games can use. Windows has four places for Xbox controllers.</summary>
    public static int Limit(OutputMode mode) => mode switch { OutputMode.Xbox => 4, OutputMode.PlayStation => 8, _ => int.MaxValue };

    /// <summary>The first player that is connected. Only this one moves the mouse.</summary>
    public uint? ActiveId => slots.Find(s => s.Connected.Count > 0)?.Connected[0].Id;

    /// <summary>The mode of players that don't have their own.</summary>
    public OutputMode Mode { get; private set; } = mode;
    public bool HasVirtualPad => slots.Exists(s => s.Virtual != null);

    public IEnumerable<Player> Players =>
        slots.Select(s => new Player(s.Number, s.Connected.Count > 0 ? s.Connected[0].Id : null, s.Virtual != null || HasPlace(ModeOf(s.Number)), s.Last, ModeOf(s.Number)));

    OutputMode ModeOf(int number) => own.TryGetValue(number, out var m) ? m : Mode;

    // Who has a place keeps it, so a returning player with a lower number takes it from nobody
    bool HasPlace(OutputMode m) => slots.Count(s => s.Virtual != null && ModeOf(s.Number) == m) < Limit(m);

    /// <summary>Controller id, large motor, small motor. Raised from <see cref="Tick"/>.</summary>
    public event Action<uint, byte, byte>? RumbleRequested;

    IEnumerable<PadInfo> Connected => slots.SelectMany(s => s.Connected);

    /// <summary>Whether this connection is the one its player uses.</summary>
    public bool IsActive(uint id) => slots.Exists(s => s.Connected.Count > 0 && s.Connected[0].Id == id);

    /// <summary>Changes what games see, for everyone without an own mode.</summary>
    /// <exception cref="HideFailedException"/>
    public void SetMode(OutputMode next) => SetModes(next, own);

    /// <summary>Changes what games see. Players whose mode stays keep their virtual controller. When hiding or showing a real controller fails, all old modes stay.</summary>
    /// <param name="next">For everyone without an own mode.</param>
    /// <param name="nextOwn">Own modes by player number.</param>
    /// <exception cref="HideFailedException"/>
    public void SetModes(OutputMode next, IReadOnlyDictionary<int, OutputMode> nextOwn)
    {
        OutputMode Next(Slot s) => nextOwn.TryGetValue(s.Number, out var m) ? m : next;
        var changed = slots.Where(s => Next(s) != ModeOf(s.Number)).ToList();
        if (changed.Count > 0)
        {
            var kept = slots.Where(s => Next(s) != OutputMode.Native).SelectMany(s => s.Connected.Append(s.Last)).Select(p => p.InstanceId).ToHashSet();
            try
            {
                Switch(
                    hide: changed.Where(s => Next(s) != OutputMode.Native).SelectMany(Ids),
                    show: changed.Exists(s => Next(s) == OutputMode.Native) ? hidden.Where(id => !kept.Contains(id)) : [],
                    between: () => changed.ForEach(s => s.Remove())); // before the real ones show: a game must never see both
            }
            catch (HideFailedException)
            {
                EnsureVirtualPads();
                throw;
            }
        }
        (Mode, own) = (next, nextOwn);
        EnsureVirtualPads();
    }

    static IEnumerable<string> Ids(Slot s) => s.Connected.Select(p => p.InstanceId);

    // All of it or nothing
    void Switch(IEnumerable<string> hide, IEnumerable<string> show, Action between)
    {
        List<string> nowHidden = [], nowShown = [];
        var (toHide, toShow) = (hide.Except(hidden).ToArray(), show.Intersect(hidden).ToArray());
        try
        {
            foreach (var id in toHide)
            {
                Hide(id);
                nowHidden.Add(id);
            }
            between();
            foreach (var id in toShow)
            {
                Show(id);
                nowShown.Add(id);
            }
        }
        catch (Exception e)
        {
            foreach (var id in nowHidden) Show(id);
            foreach (var id in nowShown) Hide(id);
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
        foreach (var s in slots)
        {
            var m = ModeOf(s.Number);
            if (m != OutputMode.Native && s.Virtual == null && s.Connected.Count > 0 && HasPlace(m)) s.Create(() => createPad(m));
        }
    }

    public void OnConnected(PadInfo pad)
    {
        // Its own number, or with nobody left to play the one that is waiting: the battery ran out and another controller takes over
        var slot = slots.Find(s => s.Is(pad)) ?? (Connected.Any() ? null : slots.FirstOrDefault());
        // Hide first: a game must never see the real and the virtual controller at the same time.
        if (ModeOf(slot?.Number ?? NumberFor(pad)) != OutputMode.Native) Hide(pad.InstanceId);
        else if (hidden.Contains(pad.InstanceId)) Show(pad.InstanceId);
        if (slot == null)
        {
            var number = NumberFor(pad);
            slots.Insert(slots.Count(s => s.Number < number), slot = new Slot(number, pad));
        }
        slot.Connected.Add(pad);
        slot.Last = slot.Connected[0];
        EnsureVirtualPads();
    }

    // The remembered one if it was left open between the others, or the first free one
    int NumberFor(PadInfo pad) =>
        Numbers.TryGetValue(pad.Key, out var n) && n > 0 && slots.Exists(s => s.Number > n) && !slots.Exists(s => s.Number == n) ? n : FreeNumber();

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
            EnsureVirtualPads(); // one that had no place gets this one
        }
    }

    /// <summary>The number every controller had the last time the user chose, by <see cref="PadInfo.Key"/>.</summary>
    public IReadOnlyDictionary<string, int> Numbers { get; set; } = new Dictionary<string, int>();

    /// <summary>Gives controllers their remembered numbers back. Only those that <paramref name="fresh"/> says nobody has used yet move, so nobody changes places in the middle of a game.</summary>
    /// <exception cref="HideFailedException"/>
    public void Settle(Func<uint, bool> fresh)
    {
        bool Fresh(Slot s) => s.Connected.Count > 0 && fresh(s.Connected[0].Id);
        bool AtHome(Slot s) => Numbers.TryGetValue(s.Last.Key, out var n) && n == s.Number;
        // Every swap brings one home for good, so this ends
        while (slots.Find(s => Fresh(s) && !AtHome(s) && Numbers.TryGetValue(s.Last.Key, out var n) && slots.Exists(o => o.Number == n && Fresh(o) && !AtHome(o))) is { } lost)
            Swap(lost.Number, Numbers[lost.Last.Key]);
    }

    /// <summary>Gives a player the number of another one, who gets this one. The virtual controllers stay, so the game notices nothing but the swap. The mode belongs to the number.</summary>
    /// <exception cref="HideFailedException"/>
    public bool Swap(int number, int other)
    {
        if (number == other || slots.Find(s => s.Number == number) is not { } a || slots.Find(s => s.Number == other) is not { } b) return false;
        if (ModeOf(number) is var modeA && ModeOf(other) is var modeB && (modeA == OutputMode.Native) != (modeB == OutputMode.Native))
            Switch(hide: Ids(modeA == OutputMode.Native ? a : b), show: Ids(modeA == OutputMode.Native ? b : a), between: () => (modeA == OutputMode.Native ? a : b).Virtual?.Submit(default));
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
