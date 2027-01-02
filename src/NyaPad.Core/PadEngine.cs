using System.Collections.Concurrent;
using System.Diagnostics;

namespace NyaPad.Core;

/// <summary>
/// Runs the controller loop on its own thread. The window only reads <see cref="Status"/>, so a slow window can
/// never slow down the controller. Start and Stop are for one thread (the window's).
/// </summary>
public sealed class PadEngine(
    Func<EngineParts> build, Func<IEnumerable<string>> processNames, Action<string>? log = null, EngineTiming? timing = null) : IDisposable
{
    static readonly TimeSpan LightInterval = TimeSpan.FromMilliseconds(50); // every color is a message to the controller
    static readonly TimeSpan InputInterval = TimeSpan.FromMilliseconds(30);
    static readonly TimeSpan TestLength = TimeSpan.FromMilliseconds(500);
    const byte TestStrength = 200;
    const float HandMotion = 0.3f; // radians per second; a controller on a table turns much less
    static readonly TimeSpan StopLimit = TimeSpan.FromSeconds(4); // Windows gives a program about 5 s at shutdown

    readonly EngineTiming timing = timing ?? EngineTiming.Default;
    volatile Profile profile = Profile.Default;
    readonly ConcurrentQueue<(Order What, uint? Pad, int Number)> orders = new();
    volatile IReadOnlyDictionary<int, Rgb> playerColors = new Dictionary<int, Rgb>();
    volatile IReadOnlyDictionary<int, Profile> playerProfiles = new Dictionary<int, Profile>();
    volatile IReadOnlyDictionary<string, int> playerNumbers = new Dictionary<string, int>();
    volatile int watch = 1;
    long idleTicks; // 0 = never
    volatile EngineStatus status = new(EngineState.Stopped);
    Thread? thread;
    CancellationTokenSource stop = new();

    public EngineStatus Status => status;

    /// <summary>May be replaced at any time, from any thread. Takes effect right away.</summary>
    public Profile Profile { get => profile; set => profile = value; }

    /// <summary>Switch a Bluetooth controller off when it is not used for this long. Zero is never.</summary>
    public TimeSpan IdleOff { get => new(Interlocked.Read(ref idleTicks)); set => Interlocked.Exchange(ref idleTicks, value.Ticks); }

    public void Start()
    {
        if (thread is { IsAlive: true }) return;
        stop = new CancellationTokenSource();
        status = new EngineStatus(EngineState.Starting);
        var token = stop.Token;
        thread = new Thread(() => Run(token)) { IsBackground = true, Name = "NyaPad engine", Priority = ThreadPriority.AboveNormal };
        thread.Start();
    }

    /// <summary>Returns when the real controller is visible again.</summary>
    public void Stop()
    {
        stop.Cancel();
        if (thread is not { IsAlive: true }) return;
        if (!thread.Join(StopLimit)) log?.Invoke("Engine did not stop in time");
    }

    enum Order { Rumble, Disconnect, Number }

    /// <summary>The light color of a player, by number. The others have the color of the profile.</summary>
    public IReadOnlyDictionary<int, Rgb> PlayerColors { get => playerColors; set => playerColors = value; }

    /// <summary>Profiles of players that have their own one, by number, with their own mode. The others use <see cref="Profile"/>. Replace it as a whole.</summary>
    public IReadOnlyDictionary<int, Profile> PlayerProfiles { get => playerProfiles; set => playerProfiles = value; }

    /// <summary>The remembered numbers of the controllers, by <see cref="PadInfo.Key"/>. Replace it as a whole.</summary>
    public IReadOnlyDictionary<string, int> PlayerNumbers { get => playerNumbers; set => playerNumbers = value; }

    /// <summary>The user chose other numbers. Raised on the engine thread.</summary>
    public event Action<IReadOnlyDictionary<string, int>>? NumbersChosen;

    /// <summary>The player whose input, light and delay are in <see cref="Status"/>. 1 is the first connected one.</summary>
    public int Watch { get => watch; set => watch = value; }

    /// <summary>Shakes a controller for a moment at the strength the profile allows. Without an id the first player's.</summary>
    public void TestRumble(uint? pad = null) => orders.Enqueue((Order.Rumble, pad, 0));

    /// <summary>Switches a controller off if it is connected by Bluetooth, or without an id all of them. The PS button turns it on again.</summary>
    public void Disconnect(uint? pad = null) => orders.Enqueue((Order.Disconnect, pad, 0));

    /// <summary>Makes this controller the player with this number; who had it gets the old one.</summary>
    public void SetNumber(uint pad, int number) => orders.Enqueue((Order.Number, pad, number));

    /// <summary>A connected controller. Only used by the engine's thread.</summary>
    sealed class Live(PadInfo pad, Profile profile, TimeSpan now)
    {
        public readonly PadInfo Pad = pad;
        public Profile Profile = profile; // of the player it is
        public OutputMode Mode = profile.Output; // what games see now
        public readonly IdleWatch Watch = new(now);
        public TouchClick Click = new();
        public PadState Input;
        public bool FirstState = true, Touched, Charging, Pressed;
        public int? Battery;
        public Rgb? SentLight;
        public TriggerSettings SentTriggers = TriggerSettings.Off;
        public TimeSpan RepeatLight; // a controller can miss a command, and a steady light would never be sent again
        public (byte Large, byte Small)? Asked; // what the game wants now, before the strength setting
        public TimeSpan? TestEnds;
        public readonly TriggerFeel Feel = new();
        public (byte Large, byte Small) Felt; // the imitated trigger effect that is on now
    }

    /// <summary>The controllers were shown again by hand after a failure.</summary>
    public void MarkRestored()
    {
        if (thread is not { IsAlive: true }) status = new EngineStatus(EngineState.Stopped);
    }

    public void Dispose() => Stop();

    void Run(CancellationToken token)
    {
        try
        {
            Loop(token);
            status = new EngineStatus(EngineState.Stopped);
        }
        catch (DriverMissingException e)
        {
            log?.Invoke(e.Message);
            status = new EngineStatus(EngineState.DriverMissing, MissingDriver: e.Driver);
        }
        catch (Exception e)
        {
            log?.Invoke(e.ToString());
            status = new EngineStatus(EngineState.Failed, Error: e.Message, RestoreFailed: e is RestoreFailedException);
        }
    }

    void Loop(CancellationToken token)
    {
        var parts = build();
        using var resources = parts.Resources;
        using var source = parts.CreateSource();
        using var session = new PadSession(parts.CreatePad, parts.Hider, timing.KeepAlive, profile.Output);

        var clock = Stopwatch.StartNew();
        var delay = new LatencyMeter(); // of the active controller, for the window
        var total = new LatencyMeter(); // for the log
        var (rounds, polls, lights) = (new LatencyMeter(), new LatencyMeter(), new LatencyMeter()); // for the log
        var roundStart = TimeSpan.Zero;
        uint? first = null; // the first player's controller, as last seen
        uint? shown = null; // the controller in the status
        var nextDelay = TimeSpan.Zero;
        var pads = new Dictionary<uint, Live>();
        var idleOff = IdleOff;
        orders.Clear();
        var lasting = parts.DamagedLedger is { } file
            ? L.T($"The list of hidden controllers was damaged and moved to {file}. If games can't see the controller, untick it in HidHide Configuration Client.", $"Catatan controller tersembunyi rusak dan dipindah ke {file}. Kalau controllermu tidak terlihat di game, hapus centangnya di HidHide Configuration Client.")
            : null;

        (uint Pad, bool On)? sentMotion = null;
        var mouse = new MouseControl(parts.Mouse);
        var nextLight = TimeSpan.Zero;
        var (inputChanged, nextInputs) = (false, TimeSpan.Zero);

        IEnumerable<Live> Active() => pads.Values.Where(l => session.IsActive(l.Pad.Id));

        // The game's rumble or the test, and the imitated trigger effect: the stronger one wins
        void Rumble(Live l)
        {
            if (l.Mode == OutputMode.Native) return;
            var (large, small) = l.TestEnds != null ? (TestStrength, TestStrength) : l.Asked ?? default;
            source.Rumble(l.Pad.Id, Math.Max(ProfileMapper.Rumble(large, l.Profile), l.Felt.Large), Math.Max(ProfileMapper.Rumble(small, l.Profile), l.Felt.Small));
        }

        void RumbleOff(Live l)
        {
            (l.Asked, l.Felt) = (null, default);
            source.Rumble(l.Pad.Id, 0, 0);
        }

        void FeelTriggers(Live l)
        {
            if (l.Pad.HasTriggers) return; // it has the real thing
            var felt = l.Feel.Update(l.Input, l.Mode != OutputMode.Native && session.IsActive(l.Pad.Id) ? l.Profile.Triggers : TriggerSettings.Off, clock.Elapsed);
            if (felt == l.Felt) return;
            l.Felt = felt;
            Rumble(l);
        }

        void ShowLight()
        {
            nextLight = clock.Elapsed + LightInterval;
            var several = session.Players.Count() > 1;
            foreach (var player in session.Players)
            {
                if (player.Active is not { } id) continue;
                var l = pads[id];
                if (l.Mode == OutputMode.Native) continue;
                var light = l.Profile.Light;
                if (several && playerColors.TryGetValue(player.Number, out var own)) light = light with { Color = own, Mode = light.Mode == LightMode.Rainbow ? LightMode.Solid : light.Mode };
                var color = LightEffect.At(light, clock.Elapsed, l.Battery, l.Charging);
                if (id == shown && status.Light != color) status = status with { Light = color };
                if (!l.Pad.HasLight || l.SentLight == color && clock.Elapsed < l.RepeatLight) continue;
                (l.SentLight, l.RepeatLight) = (color, clock.Elapsed + timing.LightRepeat);
                source.SetLight(id, color);
            }
        }

        // Sends what is pressed on a controller to the game, and the first player's touches to the mouse
        void Send(Live l)
        {
            if (l.Mode == OutputMode.Native) return; // games read the controller themselves
            var (p, state) = (l.Profile, l.Input);
            var touch = l.Click.Update(state, p.Touchpad, clock.Elapsed);
            session.OnState(l.Pad.Id, ProfileMapper.Map(state, p, touch));
            if (l.Pad.Id != session.ActiveId) return;
            mouse.Touch(state.Touch, p.Touchpad, state.Second, clock.Elapsed, (state.Buttons & PadButtons.Touchpad) != 0);
            mouse.Hold(touch switch
            {
                TouchAction.MouseLeft => MouseButtons.Left,
                TouchAction.MouseRight => MouseButtons.Right,
                TouchAction.MouseMiddle => MouseButtons.Middle,
                _ => MouseButtons.None,
            });
        }

        void ShowTriggers()
        {
            foreach (var l in pads.Values)
            {
                var wanted = l.Mode == OutputMode.Native ? TriggerSettings.Off : l.Profile.Triggers;
                if (!l.Pad.HasTriggers || l.SentTriggers == wanted) continue;
                l.SentTriggers = wanted;
                source.SetTriggers(l.Pad.Id, wanted);
            }
        }

        // The sensor adds a lot of Bluetooth traffic, so it is on only while it is used
        void ShowMotion()
        {
            if (session.ActiveId is not { } id) return;
            var on = pads[id].Profile.Gyro.Mode != GyroMode.Off && pads[id].Mode != OutputMode.Native;
            if (sentMotion is { On: true } old && old.Pad != id)
            {
                if (pads.ContainsKey(old.Pad)) source.SetMotion(old.Pad, false); // another player is the first one now
                sentMotion = null;
            }
            if (sentMotion == (id, on) || (sentMotion?.Pad != id && !on)) return;
            sentMotion = (id, on);
            source.SetMotion(id, on);
        }

        void ChangeModes(Profile main, IReadOnlyDictionary<int, Profile> own)
        {
            var modes = own.ToDictionary(p => p.Key, p => p.Value.Output);
            OutputMode Next(int number) => modes.TryGetValue(number, out var m) ? m : main.Output;
            var changed = session.Players.Where(p => p.Mode != Next(p.Number)).ToList();
            var all = session.Mode != main.Output;
            foreach (var p in changed)
            {
                if (p.Active is not { } id) continue;
                // The game loses its controller, so its "stop" would never arrive
                RumbleOff(pads[id]);
                if (Next(p.Number) != OutputMode.Native || id != session.ActiveId) continue;
                // Nothing of ours may stay on in the controller or the mouse
                mouse.Hold(MouseButtons.None);
                mouse.Reset();
                source.SetMotion(id, false);
                sentMotion = null;
            }
            try
            {
                session.SetModes(main.Output, modes);
                if (all || changed.Count > 0) status = status with { Output = session.Mode, Problem = lasting };
                if (all) log?.Invoke($"Output: {main.Output}");
                foreach (var p in changed.Where(p => modes.ContainsKey(p.Number))) log?.Invoke($"Output of player {p.Number}: {Next(p.Number)}");
            }
            catch (HideFailedException e)
            {
                log?.Invoke($"Output {main.Output}: {e}");
                status = status with { Problem = L.T("Couldn't change what games see. Close HidHide Configuration Client if it's open, then choose another mode and this one again.", "Gagal mengganti mode. Tutup HidHide Configuration Client kalau sedang terbuka, lalu pilih mode lain dan pilih mode ini lagi.") };
            }
            ShowPlayers();
            ShowTriggers();
            ShowLight();
        }

        // Until the active controller is switched off; null when that won't happen
        TimeSpan? IdleLeft() =>
            idleOff > TimeSpan.Zero && session.ActiveId is { } id && pads[id] is { Charging: false, Pad.IsBluetooth: true } l ? l.Watch.Left(clock.Elapsed, idleOff) : null;

        void TurnOffUnused()
        {
            if (idleOff != IdleOff)
            {
                // A new time counts from now, not from the last press
                idleOff = IdleOff;
                foreach (var l in pads.Values) l.Watch.Use(clock.Elapsed);
            }
            if (idleOff <= TimeSpan.Zero) return;
            foreach (var (id, l) in pads)
            {
                if (!l.Watch.IsIdle(clock.Elapsed, idleOff)) continue;
                l.Watch.Use(clock.Elapsed); // also the time until the next try
                if (!l.Pad.IsBluetooth || source.IsCharging(id)) continue;
                log?.Invoke(source.TurnOff(id) ? $"Not used for {idleOff.TotalMinutes:0} minutes, turned off" : "Not used, but turning it off failed");
            }
        }

        void TurnOffNow(uint id)
        {
            if (!pads.TryGetValue(id, out var l) || !l.Pad.IsBluetooth) return;
            var done = source.TurnOff(id);
            log?.Invoke(done ? "Turned off by the user" : "Turning the controller off failed");
            if (!done) status = status with { Problem = L.T("The controller couldn't be turned off from here. Hold its PS button for about 10 seconds instead.", "Controller tidak bisa dimatikan dari sini. Tahan tombol PS-nya sekitar 10 detik.") };
        }

        void ReadBattery(Live l) => (l.Battery, l.Charging) = (source.BatteryPercent(l.Pad.Id), source.IsCharging(l.Pad.Id));

        // Gives every controller the profile of the player it is
        void GiveProfiles()
        {
            var own = playerProfiles;
            foreach (var l in pads.Values)
            {
                var player = session.Players.FirstOrDefault(p => p.Active == l.Pad.Id);
                var mode = player.Number == 0 ? session.Mode : player.Mode;
                if (mode == OutputMode.Native && l.Mode != mode) l.SentLight = null; // the game sets it from now on
                l.Mode = mode;
                var next = own.GetValueOrDefault(player.Number) ?? profile;
                if (ReferenceEquals(next, l.Profile)) continue;
                var strength = l.Profile.Rumble;
                l.Profile = next;
                if (next.Rumble != strength && l.Asked != null) Rumble(l);
            }
        }

        void FindShown()
        {
            var number = watch;
            var next = number > 1 ? session.Players.FirstOrDefault(p => p.Number == number).Active : session.ActiveId;
            if (next == shown) return;
            shown = next;
            if (next != null) delay.Reset();
            status = status with { Input = next is { } id && pads.TryGetValue(id, out var l) ? l.Input : default };
        }

        void ShowPlayers()
        {
            GiveProfiles();
            FindShown();
            List<PlayerStatus> players = [.. session.Players.Select(p => p.Active is { } id && pads[id] is var l
                ? new PlayerStatus(p.Number, l.Pad, true, p.Plays, l.Battery, l.Charging, l.Pressed, p.Mode, l.Input)
                : new PlayerStatus(p.Number, p.Pad, false, p.Plays, Mode: p.Mode))];
            var main = session.ActiveId is { } active ? pads[active] : null;
            status = status with { Players = players.SequenceEqual(status.Players) ? status.Players : players, Battery = main?.Battery, Charging = main?.Charging ?? false };
        }

        void ShowActive()
        {
            var active = session.ActiveId is { } id ? pads[id] : null;
            foreach (var l in pads.Values) ReadBattery(l);
            if (active?.Pad.Id != first)
            {
                first = active?.Pad.Id;
                foreach (var l in pads.Values) l.Click = new TouchClick();
                mouse.Reset();
                mouse.Hold(MouseButtons.None);
            }
            FindShown();
            status = status with
            {
                Pad = active?.Pad,
                WaitingForReturn = active == null && session.HasVirtualPad,
                DelayMs = delay.AverageMs,
                MaxDelayMs = delay.MaxMs,
                IdleLeft = IdleLeft(),
            };
            ShowPlayers();
            ShowLight();
            ShowMotion();
            ShowTriggers();
        }

        void SwapNumbers(uint id, int number)
        {
            if (session.Players.FirstOrDefault(p => p.Active == id) is not { Number: > 0 } from) return;
            try
            {
                if (!session.Swap(from.Number, number)) return;
            }
            catch (HideFailedException e)
            {
                log?.Invoke($"Swap: {e}");
                status = status with { Problem = L.T("The players couldn't be swapped. Close HidHide Configuration Client if it's open, then try again.", "Pemainnya gagal ditukar. Tutup HidHide Configuration Client kalau sedang terbuka, lalu coba lagi.") };
                return;
            }
            foreach (var l in Active()) RumbleOff(l); // that was for the player it was before
            session.Numbers = playerNumbers = NyaPad.Core.PlayerNumbers.Remember(playerNumbers, session.Players);
            NumbersChosen?.Invoke(playerNumbers);
            log?.Invoke($"Player {from.Number} is player {number} now");
            ShowActive();
            foreach (var l in Active()) Send(l);
        }

        source.Problem += text =>
        {
            log?.Invoke(text);
            status = status with { Problem = text };
        };
        source.Connected += pad =>
        {
            try
            {
                session.Numbers = playerNumbers;
                session.OnConnected(pad);
            }
            catch (HideFailedException e)
            {
                log?.Invoke($"{pad.InstanceId}: {e}");
                status = status with { Problem = L.T($"{pad.Name} couldn't be hidden, so it isn't used yet. Close HidHide Configuration Client if it's open, then reconnect the controller.", $"{pad.Name} tidak bisa disembunyikan, jadi belum dipakai. Tutup HidHide Configuration Client kalau sedang terbuka, lalu sambungkan ulang controllernya.") };
                return;
            }
            pads[pad.Id] = new Live(pad, profile, clock.Elapsed);
            status = status with { Problem = lasting };
            try
            {
                session.Settle(id => !pads[id].Watch.Used);
            }
            catch (HideFailedException e)
            {
                log?.Invoke($"Numbers not restored: {e}"); // everyone keeps the number they have
            }
            ShowActive();
            log?.Invoke($"Connected: {pad.Name}, {(pad.IsBluetooth ? "Bluetooth" : "USB")}, touchpads: {pad.Touchpads}, player {session.Players.FirstOrDefault(p => p.Active == pad.Id).Number}, {pad.InstanceId}");
        };
        source.Ready += id =>
        {
            if (!session.IsActive(id)) return;
            pads[id].SentLight = null;
            pads[id].SentTriggers = TriggerSettings.Off;
            ShowTriggers();
            ShowLight();
        };
        source.Disconnected += id =>
        {
            session.OnDisconnected(id, clock.Elapsed);
            if (!pads.Remove(id)) return;
            ShowActive();
            log?.Invoke($"Disconnected, connections left: {pads.Count}");
        };
        source.StateChanged += (id, state, at) =>
        {
            if (!pads.TryGetValue(id, out var l)) return;
            l.Watch.See(state, clock.Elapsed);
            l.Input = state;
            inputChanged = true;
            if (!session.IsActive(id)) return;
            Send(l);
            var ms = (source.NowNs - at) / 1e6;
            var main = id == shown;
            if (l.FirstState) l.FirstState = false; // includes hiding the controller
            else
            {
                if (main) delay.Add(ms);
                total.Add(ms);
            }
            if (state.Touch.Down && !l.Touched) log?.Invoke("First touch on the touchpad");
            if (!state.Touch.Down && (state.Buttons & PadButtons.Touchpad) != 0 && !l.Touched) log?.Invoke("Touchpad clicked without a touch");
            l.Touched |= state.Touch.Down;
            if (main) status = status with { Input = state };
            if (l.Pressed == (state.Buttons != 0)) return;
            l.Pressed = !l.Pressed;
            ShowPlayers();
        };
        source.Moved += (id, motion) =>
        {
            if (Math.Max(Math.Abs(motion.Yaw), Math.Abs(motion.Pitch)) > HandMotion && pads.TryGetValue(id, out var l)) l.Watch.Use(clock.Elapsed);
            if (id == session.ActiveId && pads[id].Mode != OutputMode.Native) mouse.Gyro(motion, pads[id].Profile.Gyro, pads[id].Input.LeftTrigger);
        };
        session.RumbleRequested += (id, large, small) =>
        {
            var l = pads[id];
            l.Asked = (large, small);
            Rumble(l);
        };

        status = status with { State = EngineState.Running, Problem = lasting, Output = session.Mode };
        log?.Invoke($"Engine running, {parts.Restored} controller(s) restored from the last session");

        var nextBattery = timing.Battery;
        var nextConflicts = TimeSpan.Zero;
        Task<IReadOnlyList<string>>? conflicts = null;
        var (applied, appliedOwn) = (profile, playerProfiles);
        ChangeModes(applied, appliedOwn);
        void Step()
        {
            var now = clock.Elapsed;
            if (roundStart != TimeSpan.Zero) rounds.Add((now - roundStart).TotalMilliseconds);
            roundStart = now;
            source.Poll();
            polls.Add((clock.Elapsed - now).TotalMilliseconds);
            if (!ReferenceEquals(applied, profile) || !ReferenceEquals(appliedOwn, playerProfiles))
            {
                // A button held during the change must not stay pressed in the game
                (applied, appliedOwn) = (profile, playerProfiles);
                GiveProfiles();
                ChangeModes(applied, appliedOwn);
                foreach (var l in Active()) Send(l);
                ShowMotion();
                ShowTriggers();
            }
            FindShown();
            while (orders.TryDequeue(out var order))
            {
                if (order.What == Order.Number) SwapNumbers(order.Pad!.Value, order.Number);
                else if (order.What == Order.Disconnect)
                    foreach (var id in order.Pad is { } one ? [one] : Active().Select(l => l.Pad.Id).ToArray()) TurnOffNow(id);
                else if ((order.Pad ?? session.ActiveId) is { } shaken && pads.TryGetValue(shaken, out var l) && l.Mode != OutputMode.Native)
                {
                    l.TestEnds = clock.Elapsed + TestLength;
                    Rumble(l);
                }
            }
            TurnOffUnused();
            foreach (var l in pads.Values)
            {
                if (l.TestEnds <= clock.Elapsed)
                {
                    l.TestEnds = null;
                    Rumble(l);
                }
                FeelTriggers(l);
                if (l.Click.Due <= clock.Elapsed && session.IsActive(l.Pad.Id)) Send(l);
            }
            mouse.Tick(clock.Elapsed);
            session.Tick(clock.Elapsed);
            if (session.Players.Count() != status.Players.Count) ShowPlayers(); // one who didn't return in time
            if (status.WaitingForReturn && !session.HasVirtualPad) status = status with { WaitingForReturn = false };

            if (clock.Elapsed >= nextLight)
            {
                var before = clock.Elapsed;
                ShowLight();
                lights.Add((clock.Elapsed - before).TotalMilliseconds);
            }

            // For the drawings of all players; for every state it would be a lot of work that nobody sees
            if (inputChanged && clock.Elapsed >= nextInputs)
            {
                (inputChanged, nextInputs) = (false, clock.Elapsed + InputInterval);
                ShowPlayers();
            }

            if (clock.Elapsed >= nextDelay)
            {
                nextDelay = clock.Elapsed + timing.Delay;
                status = status with { DelayMs = delay.AverageMs, MaxDelayMs = delay.MaxMs, IdleLeft = IdleLeft() };
            }

            if (clock.Elapsed >= nextBattery)
            {
                nextBattery = clock.Elapsed + timing.Battery;
                foreach (var l in pads.Values) ReadBattery(l);
                ShowPlayers();
            }

            // Listing processes takes many milliseconds, so it never happens on this thread.
            if (conflicts == null && clock.Elapsed >= nextConflicts)
                conflicts = Task.Run(() => ConflictCheck.Find(processNames()), CancellationToken.None);
            if (conflicts is { IsCompleted: true })
            {
                if (conflicts.IsCompletedSuccessfully && !conflicts.Result.SequenceEqual(status.Conflicts))
                    status = status with { Conflicts = conflicts.Result };
                conflicts = null;
                nextConflicts = clock.Elapsed + timing.Conflicts;
            }
            Thread.Sleep(1);
        }

        try
        {
            while (!token.IsCancellationRequested) Step();
        }
        catch (Exception e)
        {
            log?.Invoke(e.ToString()); // now: an error while cleaning up would replace it
            throw;
        }
        finally
        {
            mouse.Hold(MouseButtons.None);
            foreach (var l in pads.Values.Where(l => l.Felt != default)) source.Rumble(l.Pad.Id, 0, 0);
            foreach (var l in pads.Values.Where(l => l.SentTriggers != TriggerSettings.Off)) source.SetTriggers(l.Pad.Id, TriggerSettings.Off); // they would stay stiff
        }
        log?.Invoke($"Engine stopped after {clock.Elapsed:hh\\:mm\\:ss}, {total.Count} inputs, average {total.AverageMs:0.000} ms, maximum {total.MaxMs:0.00} ms");
        log?.Invoke($"Time between reads: average {rounds.AverageMs:0.00} ms, maximum {rounds.MaxMs:0.0} ms. Longest read {polls.MaxMs:0.0} ms, longest light change {lights.MaxMs:0.0} ms");
    }
}
