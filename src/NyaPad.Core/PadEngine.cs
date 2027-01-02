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
    static readonly TimeSpan TestLength = TimeSpan.FromMilliseconds(500);
    const byte TestStrength = 200;
    const float HandMotion = 0.3f; // radians per second; a controller on a table turns much less
    static readonly TimeSpan StopLimit = TimeSpan.FromSeconds(4); // Windows gives a program about 5 s at shutdown

    readonly EngineTiming timing = timing ?? EngineTiming.Default;
    volatile Profile profile = Profile.Default;
    volatile bool testRumble, disconnect;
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

    /// <summary>Shakes the controller for a moment at the strength the profile allows.</summary>
    public void TestRumble() => testRumble = true;

    /// <summary>Switches the active controller off if it is connected by Bluetooth. Its PS button turns it on again.</summary>
    public void Disconnect() => disconnect = true;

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
        uint? measured = null;
        var firstState = false;
        var touched = false; // for the log
        var nextDelay = TimeSpan.Zero;
        var pads = new Dictionary<uint, PadInfo>();
        var watches = new Dictionary<uint, IdleWatch>();
        var idleOff = IdleOff;
        disconnect = false;
        var lasting = parts.DamagedLedger is { } file
            ? L.T($"The list of hidden controllers was damaged and moved to {file}. If games can't see the controller, untick it in HidHide Configuration Client.", $"Catatan controller tersembunyi rusak dan dipindah ke {file}. Kalau controllermu tidak terlihat di game, hapus centangnya di HidHide Configuration Client.")
            : null;

        (uint Pad, Rgb Color)? sentLight = null;
        (uint Pad, bool On)? sentMotion = null;
        var mouse = new MouseControl(parts.Mouse);
        var click = new TouchClick();
        var charging = false;
        var nextLight = TimeSpan.Zero;
        var repeatLight = TimeSpan.Zero; // a controller can miss a command, and a steady light would never be sent again

        (uint Pad, byte Large, byte Small)? asked = null; // what the game wants now, before the strength setting
        void Rumble(uint id, byte large, byte small)
        {
            var p = profile;
            source.Rumble(id, ProfileMapper.Rumble(large, p), ProfileMapper.Rumble(small, p));
        }

        void RumbleAsAsked()
        {
            if (session.ActiveId is not { } id || session.Mode == OutputMode.Native) return;
            var (large, small) = asked is { } a && a.Pad == id ? (a.Large, a.Small) : ((byte)0, (byte)0);
            Rumble(id, large, small);
        }

        void ShowLight()
        {
            nextLight = clock.Elapsed + LightInterval;
            if (session.Mode == OutputMode.Native || session.ActiveId is not { } id) return;
            var color = LightEffect.At(profile.Light, clock.Elapsed, status.Battery, charging);
            if (sentLight == (id, color) && clock.Elapsed < repeatLight) return;
            sentLight = (id, color);
            repeatLight = clock.Elapsed + timing.LightRepeat;
            source.SetLight(id, color);
            status = status with { Light = color };
        }

        // Sends what is pressed on the active controller to the game and the mouse
        void Send(uint id, in PadState state)
        {
            if (session.Mode == OutputMode.Native) return; // games read the controller themselves
            var p = profile;
            var touch = click.Update(state, p.Touchpad, clock.Elapsed);
            session.OnState(id, ProfileMapper.Map(state, p, touch));
            mouse.Touch(state.Touch, p.Touchpad, state.Second, clock.Elapsed, (state.Buttons & PadButtons.Touchpad) != 0);
            mouse.Hold(touch switch
            {
                TouchAction.MouseLeft => MouseButtons.Left,
                TouchAction.MouseRight => MouseButtons.Right,
                TouchAction.MouseMiddle => MouseButtons.Middle,
                _ => MouseButtons.None,
            });
        }

        // The sensor adds a lot of Bluetooth traffic, so it is on only while it is used
        void ShowMotion()
        {
            if (session.ActiveId is not { } id) return;
            var on = profile.Gyro.Mode != GyroMode.Off && session.Mode != OutputMode.Native;
            if (sentMotion == (id, on) || (sentMotion?.Pad != id && !on)) return;
            sentMotion = (id, on);
            source.SetMotion(id, on);
        }

        void ChangeMode(OutputMode next)
        {
            // The game loses its controller, so its "stop" would never arrive
            asked = null;
            if (session.ActiveId is { } shaking) source.Rumble(shaking, 0, 0);
            try
            {
                if (next == OutputMode.Native)
                {
                    // Nothing of ours may stay on in the controller or the mouse
                    mouse.Hold(MouseButtons.None);
                    mouse.Reset();
                    if (session.ActiveId is { } id) source.SetMotion(id, false);
                    sentMotion = null;
                    sentLight = null;
                }
                session.SetMode(next);
                status = status with { Output = session.Mode, Problem = lasting };
                log?.Invoke($"Output: {next}");
            }
            catch (HideFailedException e)
            {
                log?.Invoke($"Output {next}: {e}");
                status = status with { Problem = L.T("Couldn't change what games see. Close HidHide Configuration Client if it's open, then choose another mode and this one again.", "Gagal mengganti mode. Tutup HidHide Configuration Client kalau sedang terbuka, lalu pilih mode lain dan pilih mode ini lagi.") };
            }
            ShowLight();
        }

        // Until the active controller is switched off; null when that won't happen
        TimeSpan? IdleLeft() =>
            idleOff > TimeSpan.Zero && !charging && session.ActiveId is { } id && pads[id].IsBluetooth ? watches[id].Left(clock.Elapsed, idleOff) : null;

        void TurnOffUnused()
        {
            if (idleOff != IdleOff)
            {
                // A new time counts from now, not from the last press
                idleOff = IdleOff;
                foreach (var w in watches.Values) w.Use(clock.Elapsed);
            }
            if (idleOff <= TimeSpan.Zero) return;
            foreach (var (id, w) in watches)
            {
                if (!w.IsIdle(clock.Elapsed, idleOff)) continue;
                w.Use(clock.Elapsed); // also the time until the next try
                if (!pads[id].IsBluetooth || source.IsCharging(id)) continue;
                log?.Invoke(source.TurnOff(id) ? $"Not used for {idleOff.TotalMinutes:0} minutes, turned off" : "Not used, but turning it off failed");
            }
        }

        void TurnOffNow()
        {
            if (session.ActiveId is not { } id || !pads[id].IsBluetooth) return;
            var done = source.TurnOff(id);
            log?.Invoke(done ? "Turned off by the user" : "Turning the controller off failed");
            if (!done) status = status with { Problem = L.T("The controller couldn't be turned off from here. Hold its PS button for about 10 seconds instead.", "Controller tidak bisa dimatikan dari sini. Tahan tombol PS-nya sekitar 10 detik.") };
        }

        void ShowActive()
        {
            var active = session.ActiveId is { } id ? pads.GetValueOrDefault(id) : null;
            charging = active != null && source.IsCharging(active.Id);
            if (active != null && active.Id != measured)
            {
                (measured, firstState) = (active.Id, true);
                delay.Reset();
            }
            click = new TouchClick();
            mouse.Reset();
            mouse.Hold(MouseButtons.None);
            status = status with
            {
                Pad = active,
                Battery = active == null ? null : source.BatteryPercent(active.Id),
                Charging = charging,
                WaitingForReturn = active == null && session.HasVirtualPad,
                Input = default,
                DelayMs = delay.AverageMs,
                MaxDelayMs = delay.MaxMs,
                IdleLeft = IdleLeft(),
            };
            ShowLight();
            ShowMotion();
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
                session.OnConnected(pad);
            }
            catch (HideFailedException e)
            {
                log?.Invoke($"{pad.InstanceId}: {e}");
                status = status with { Problem = L.T($"{pad.Name} couldn't be hidden, so it isn't used yet. Close HidHide Configuration Client if it's open, then reconnect the controller.", $"{pad.Name} tidak bisa disembunyikan, jadi belum dipakai. Tutup HidHide Configuration Client kalau sedang terbuka, lalu sambungkan ulang controllernya.") };
                return;
            }
            pads[pad.Id] = pad;
            watches[pad.Id] = new IdleWatch(clock.Elapsed);
            touched = false;
            status = status with { Problem = lasting };
            ShowActive();
            log?.Invoke($"Connected: {pad.Name}, {(pad.IsBluetooth ? "Bluetooth" : "USB")}, touchpads: {pad.Touchpads}, {pad.InstanceId}");
        };
        source.Ready += id =>
        {
            if (id != session.ActiveId) return;
            sentLight = null;
            ShowLight();
        };
        source.Disconnected += id =>
        {
            session.OnDisconnected(id, clock.Elapsed);
            watches.Remove(id);
            if (!pads.Remove(id)) return;
            ShowActive();
            log?.Invoke($"Disconnected, connections left: {pads.Count}");
        };
        source.StateChanged += (id, state, at) =>
        {
            if (watches.TryGetValue(id, out var watch)) watch.See(state, clock.Elapsed);
            if (id != session.ActiveId) return;
            Send(id, state);
            var ms = (source.NowNs - at) / 1e6;
            if (firstState) firstState = false; // includes hiding the controller
            else
            {
                delay.Add(ms);
                total.Add(ms);
            }
            if (state.Touch.Down && !touched) log?.Invoke("First touch on the touchpad");
            if (!state.Touch.Down && (state.Buttons & PadButtons.Touchpad) != 0 && !touched) log?.Invoke("Touchpad clicked without a touch");
            touched |= state.Touch.Down;
            status = status with { Input = state };
        };
        source.Moved += (id, motion) =>
        {
            if (Math.Max(Math.Abs(motion.Yaw), Math.Abs(motion.Pitch)) > HandMotion && watches.TryGetValue(id, out var watch)) watch.Use(clock.Elapsed);
            if (id == session.ActiveId && session.Mode != OutputMode.Native) mouse.Gyro(motion, profile.Gyro, status.Input.LeftTrigger);
        };
        session.RumbleRequested += (id, large, small) =>
        {
            asked = (id, large, small);
            Rumble(id, large, small);
        };

        status = status with { State = EngineState.Running, Problem = lasting, Output = session.Mode };
        log?.Invoke($"Engine running, {parts.Restored} controller(s) restored from the last session");

        var nextBattery = timing.Battery;
        var nextConflicts = TimeSpan.Zero;
        Task<IReadOnlyList<string>>? conflicts = null;
        var applied = profile;
        TimeSpan? testEnds = null;
        void Step()
        {
            var now = clock.Elapsed;
            if (roundStart != TimeSpan.Zero) rounds.Add((now - roundStart).TotalMilliseconds);
            roundStart = now;
            source.Poll();
            polls.Add((clock.Elapsed - now).TotalMilliseconds);
            if (!ReferenceEquals(applied, profile))
            {
                // A button held during the change must not stay pressed in the game
                var strength = applied.Rumble;
                applied = profile;
                if (applied.Output != session.Mode) ChangeMode(applied.Output);
                if (applied.Rumble != strength && asked != null) RumbleAsAsked();
                if (session.ActiveId is { } held) Send(held, status.Input);
                ShowMotion();
            }
            if (testRumble)
            {
                testRumble = false;
                if (session.ActiveId is { } shaken && session.Mode != OutputMode.Native)
                {
                    Rumble(shaken, TestStrength, TestStrength);
                    testEnds = clock.Elapsed + TestLength;
                }
            }
            if (disconnect)
            {
                disconnect = false;
                TurnOffNow();
            }
            TurnOffUnused();
            if (testEnds <= clock.Elapsed)
            {
                testEnds = null;
                RumbleAsAsked();
            }
            mouse.Tick(clock.Elapsed);
            if (click.Due <= clock.Elapsed && session.ActiveId is { } tapped) Send(tapped, status.Input);
            session.Tick(clock.Elapsed);
            if (status.WaitingForReturn && !session.HasVirtualPad) status = status with { WaitingForReturn = false };

            if (clock.Elapsed >= nextLight)
            {
                var before = clock.Elapsed;
                ShowLight();
                lights.Add((clock.Elapsed - before).TotalMilliseconds);
            }

            if (clock.Elapsed >= nextDelay)
            {
                nextDelay = clock.Elapsed + timing.Delay;
                status = status with { DelayMs = delay.AverageMs, MaxDelayMs = delay.MaxMs, IdleLeft = IdleLeft() };
            }

            if (clock.Elapsed >= nextBattery)
            {
                nextBattery = clock.Elapsed + timing.Battery;
                if (session.ActiveId is { } id)
                {
                    charging = source.IsCharging(id);
                    status = status with { Battery = source.BatteryPercent(id), Charging = charging };
                }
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
        }
        log?.Invoke($"Engine stopped after {clock.Elapsed:hh\\:mm\\:ss}, {total.Count} inputs, average {total.AverageMs:0.000} ms, maximum {total.MaxMs:0.00} ms");
        log?.Invoke($"Time between reads: average {rounds.AverageMs:0.00} ms, maximum {rounds.MaxMs:0.0} ms. Longest read {polls.MaxMs:0.0} ms, longest light change {lights.MaxMs:0.0} ms");
    }
}
