using System.Collections.Concurrent;
using NyaPad.Core;

namespace NyaPad.Tests;

public sealed class PadEngineTests : IDisposable
{
    static readonly PadInfo Pad = new(1, "DS4", "A", IsBluetooth: true);

    readonly ConcurrentQueue<string> log = new();
    readonly FakeSource source;
    readonly PadEngine engine;
    readonly List<string> processes = [];
    bool driverMissing;
    string? damagedLedger;
    bool failHide, failUnhide;
    readonly FakeMouse mouse = new();
    volatile FakePad? virtualPad;
    readonly ConcurrentQueue<XboxState> submitted = new();
    readonly ConcurrentQueue<string> messages = new();
    int builds;

    public PadEngineTests()
    {
        source = new FakeSource(log);
        engine = new PadEngine(() =>
        {
            builds++;
            if (driverMissing) throw new DriverMissingException(Driver.ViGEmBus);
            return new EngineParts(_ => new FakePad(submitted, p => virtualPad = p), new FakeHider(log, () => failHide, () => failUnhide), () => source, 0, damagedLedger, new Resources(log), mouse);
        }, () => { lock (processes) return [.. processes]; }, messages.Enqueue,
        new EngineTiming(KeepAlive: TimeSpan.FromMilliseconds(300), Battery: TimeSpan.FromMilliseconds(30), Conflicts: TimeSpan.FromMilliseconds(30), Delay: TimeSpan.FromMilliseconds(30), LightRepeat: TimeSpan.FromMilliseconds(400)));
    }

    public void Dispose() => engine.Dispose();

    void Wait(Func<EngineStatus, bool> until)
    {
        Assert.True(SpinWait.SpinUntil(() => until(engine.Status), TimeSpan.FromSeconds(3)), $"Stuck at {engine.Status}");
    }

    void StartWithPad()
    {
        engine.Start();
        source.Do(s => s.Connect(Pad));
        Wait(s => s.Pad != null);
    }

    [Fact]
    public void Start_reaches_running()
    {
        engine.Start();
        Wait(s => s.State == EngineState.Running);
    }

    [Fact]
    public void Connected_pad_shows_in_status()
    {
        StartWithPad();
        Assert.Equal(Pad, engine.Status.Pad);
    }

    [Fact]
    public void Input_shows_in_status()
    {
        StartWithPad();
        var pressed = new PadState { Buttons = PadButtons.Cross };
        source.Do(s => s.Send(1, pressed));
        Wait(s => s.Input == pressed);
    }

    [Fact]
    public void Battery_is_read_again_later()
    {
        StartWithPad();
        Assert.Null(engine.Status.Battery);
        source.Battery = 80;
        Wait(s => s.Battery == 80);
        source.Charging = true;
        Wait(s => s.Charging);
    }

    [Fact]
    public void Lost_pad_shows_waiting_until_the_keep_alive_ends()
    {
        StartWithPad();
        source.Do(s => s.Send(1, new PadState { Buttons = PadButtons.Cross }));
        source.Do(s => s.Lose(1));
        Wait(s => s.Pad == null);
        Assert.True(engine.Status.WaitingForReturn);
        Assert.Equal(default, engine.Status.Input);
        Wait(s => !s.WaitingForReturn);
    }

    [Fact]
    public void Missing_driver_is_reported_and_start_works_after_installing()
    {
        driverMissing = true;
        engine.Start();
        Wait(s => s.State == EngineState.DriverMissing);
        Assert.Equal(Driver.ViGEmBus, engine.Status.MissingDriver);

        driverMissing = false;
        engine.Start();
        Wait(s => s.State == EngineState.Running);
        Assert.Null(engine.Status.MissingDriver);
    }

    [Fact]
    public void Error_in_the_loop_restores_the_controller()
    {
        StartWithPad();
        source.Do(_ => throw new InvalidOperationException("boom"));
        Wait(s => s.State == EngineState.Failed);
        Assert.Equal("boom", engine.Status.Error);
        Assert.Null(engine.Status.Pad);
        Assert.Contains("unhide:A", log);
    }

    [Fact]
    public void Stop_restores_the_controller_before_it_returns()
    {
        StartWithPad();
        engine.Stop();
        Assert.Equal(["hide:A", "unhide:A", "source gone", "resources gone"], log);
        Assert.Equal(EngineState.Stopped, engine.Status.State);
    }

    [Fact]
    public void Stop_twice_is_fine()
    {
        engine.Stop();
        StartWithPad();
        engine.Stop();
        engine.Stop();
        Assert.Equal(EngineState.Stopped, engine.Status.State);
    }

    [Fact]
    public void Start_twice_keeps_one_session()
    {
        StartWithPad();
        engine.Start();
        Thread.Sleep(50);
        Assert.Equal(1, builds);
    }

    [Fact]
    public void Conflicts_are_checked_again_while_running()
    {
        StartWithPad();
        Assert.Empty(engine.Status.Conflicts);
        lock (processes) processes.Add("DS4Windows");
        Wait(s => s.Conflicts.Count == 1);
        lock (processes) processes.Clear();
        Wait(s => s.Conflicts.Count == 0);
    }

    [Fact]
    public void Pad_that_cannot_be_hidden_is_explained_and_not_used()
    {
        failHide = true;
        engine.Start();
        source.Do(s => s.Connect(Pad));
        Wait(s => s.Problem != null);
        Assert.Null(engine.Status.Pad);
        Assert.Equal(EngineState.Running, engine.Status.State);

        failHide = false;
        source.Do(s => s.Lose(1));
        source.Do(s => s.Connect(Pad with { Id = 2 }));
        Wait(s => s.Pad != null);
        Assert.Null(engine.Status.Problem);
    }

    [Fact]
    public void Damaged_ledger_stays_reported()
    {
        damagedLedger = @"C:\x\hidden.json.bad";
        StartWithPad();
        Assert.Contains(damagedLedger, engine.Status.Problem);
    }

    [Fact]
    public void Failed_restore_is_reported_until_it_was_done_by_hand()
    {
        StartWithPad();
        failUnhide = true;
        engine.Stop();
        Assert.Equal(EngineState.Failed, engine.Status.State);
        Assert.True(engine.Status.RestoreFailed);

        engine.MarkRestored();
        Assert.Equal(EngineState.Stopped, engine.Status.State);
        Assert.False(engine.Status.RestoreFailed);
    }

    [Fact]
    public void First_error_is_logged_even_if_the_restore_fails_too()
    {
        StartWithPad();
        failUnhide = true;
        source.Do(_ => throw new InvalidOperationException("boom"));
        Wait(s => s.State == EngineState.Failed);
        Assert.True(engine.Status.RestoreFailed);
        Assert.Contains(messages, m => m.Contains("boom"));
    }

    [Fact]
    public void Other_errors_are_not_called_a_failed_restore()
    {
        StartWithPad();
        source.Do(_ => throw new InvalidOperationException("boom"));
        Wait(s => s.State == EngineState.Failed);
        Assert.False(engine.Status.RestoreFailed);
    }

    [Fact]
    public void Light_is_set_on_connecting_and_when_the_profile_changes()
    {
        StartWithPad();
        Thread.Sleep(200);
        Assert.Equal([(1u, new Rgb(0, 0, 255))], source.Lights); // once, not again and again

        engine.Profile = new Profile { Light = new() { Color = new(255, 0, 0) } };
        Wait(s => s.Light == new Rgb(255, 0, 0));
        Assert.Equal((1u, new Rgb(255, 0, 0)), source.Lights.Last());
    }

    [Fact]
    public void Light_is_set_again_after_reconnecting()
    {
        StartWithPad();
        source.Do(s => s.Lose(1));
        source.Do(s => s.Connect(Pad with { Id = 2 }));
        Wait(s => s.Pad?.Id == 2);
        Assert.Equal([(1u, new Rgb(0, 0, 255)), (2u, new Rgb(0, 0, 255))], source.Lights);
    }

    [Fact]
    public void Effects_send_at_most_twenty_colors_a_second()
    {
        engine.Profile = new Profile { Light = new() { Mode = LightMode.Rainbow } };
        StartWithPad();
        Thread.Sleep(1000);
        Assert.InRange(source.Lights.Count, 5, 24);
    }

    [Fact]
    public void Remap_changed_while_a_button_is_held_lets_the_old_one_go()
    {
        StartWithPad();
        source.Do(s => s.Send(1, new PadState { Buttons = PadButtons.Cross }));
        Wait(_ => submitted.LastOrDefault().Buttons == 0x1000);
        engine.Profile = new Profile { Buttons = ButtonMap.Default.With(PadInput.Cross, PadInput.Circle) };
        Wait(_ => submitted.Last().Buttons == 0x2000);
        Assert.Equal(PadButtons.Cross, engine.Status.Input.Buttons); // the window shows what is really pressed
    }

    [Fact]
    public void Test_rumble_follows_the_profile_and_stops()
    {
        engine.Profile = new Profile { Rumble = 50 };
        StartWithPad();
        engine.TestRumble();
        Wait(_ => source.Rumbles.Count == 2);
        Assert.Equal([(100, 100), (0, 0)], source.Rumbles.Select(r => ((int)r.Large, (int)r.Small)));
    }

    [Fact]
    public void Delay_is_shown_without_the_first_state_of_a_connection()
    {
        engine.Start();
        source.Do(s =>
        {
            s.Connect(Pad);
            s.NowNs = 20_000_000;
            s.Send(1, default); // 20 ms, mostly hiding the DS4
            s.NowNs = 1_000_000;
            s.Send(1, new PadState { LeftX = 1 });
            s.NowNs = 3_000_000;
            s.Send(1, new PadState { LeftX = 2 });
        });
        Wait(s => s.MaxDelayMs > 0);
        Assert.Equal(3, engine.Status.MaxDelayMs, 3);
        Assert.Equal(2, engine.Status.DelayMs, 3);
    }

    [Fact]
    public void Delay_starts_over_with_a_new_connection()
    {
        StartWithPad();
        source.Do(s => s.NowNs = 9_000_000);
        source.Do(s => s.Send(1, default));
        source.Do(s => s.Send(1, new PadState { LeftX = 1 }));
        Wait(s => s.MaxDelayMs > 8);
        source.Do(s => s.Lose(1));
        source.Do(s => s.Connect(Pad with { Id = 2 }));
        Wait(s => s.Pad?.Id == 2 && s.MaxDelayMs == 0);
    }

    [Fact]
    public void Tap_clicks_and_lets_go_without_new_input()
    {
        engine.Profile = new Profile { Touchpad = new() { Mouse = true } };
        StartWithPad();
        source.Do(s => s.Send(1, new PadState { Touch = new(true, 0.5f, 0.5f, 1) }));
        source.Do(s => s.Send(1, default));
        Assert.True(SpinWait.SpinUntil(() => mouse.Clicks.Length == 2, 3000));
        Assert.Equal(["Left down", "Left up"], mouse.Clicks);
    }

    static readonly Profile RightClick = new() { Touchpad = new() { Layout = TouchLayout.LeftRight } };

    void ClickRight()
    {
        engine.Profile = RightClick;
        StartWithPad();
        source.Do(s => s.Send(1, new PadState { Buttons = PadButtons.Touchpad, Touch = new(true, 0.9f, 0.5f) }));
        Assert.True(SpinWait.SpinUntil(() => mouse.Clicks.Length == 1, 3000));
        Assert.Equal(["Right down"], mouse.Clicks);
        Assert.Equal(0, submitted.Last().Buttons);
    }

    void Released() => Assert.True(SpinWait.SpinUntil(() => mouse.Clicks is [_, "Right up"], 3000));

    [Fact]
    public void Mouse_button_is_released_when_the_controller_is_lost()
    {
        ClickRight();
        source.Do(s => s.Lose(1));
        Released();
    }

    [Fact]
    public void Mouse_button_is_released_when_the_setting_changes()
    {
        ClickRight();
        engine.Profile = new Profile();
        Released();
    }

    [Fact]
    public void Mouse_button_is_released_when_the_engine_stops()
    {
        ClickRight();
        engine.Stop();
        Released();
    }

    [Fact]
    public void Motion_sensor_is_on_only_while_it_is_used()
    {
        StartWithPad();
        engine.Profile = new Profile { Gyro = new() { Mode = GyroMode.Always } };
        Wait(_ => source.Motion.LastOrDefault() == (1, true));
        source.Do(s => s.Turn(1));
        Wait(_ => mouse.X == 12);
        engine.Profile = new Profile();
        Wait(_ => source.Motion.LastOrDefault() == (1, false));
        Assert.Equal(2, source.Motion.Count);
    }

    [Fact]
    public void Native_mode_leaves_the_controller_alone()
    {
        engine.Profile = new Profile { Gyro = new() { Mode = GyroMode.Always }, Touchpad = new() { Layout = TouchLayout.LeftRight } };
        StartWithPad();
        Wait(_ => source.Motion.LastOrDefault() == (1, true));
        engine.Profile = engine.Profile with { Output = OutputMode.Native };
        Wait(s => s.Output == OutputMode.Native);
        Assert.Contains("unhide:A", log);
        Assert.Equal((1u, false), source.Motion.Last());
        Assert.Equal((0, 0), ((int)source.Rumbles.Last().Large, (int)source.Rumbles.Last().Small));
        var lights = source.Lights.Count;

        engine.Profile = engine.Profile with { Light = new() { Color = new(1, 2, 3) } };
        source.Do(s => s.Turn(1));
        source.Do(s => s.Send(1, new PadState { Buttons = PadButtons.Touchpad, Touch = new(true, 0.1f, 0.1f) }));
        Wait(s => s.Input.Buttons == PadButtons.Touchpad); // the window still shows it
        Thread.Sleep(100);
        Assert.Equal(lights, source.Lights.Count);
        Assert.Empty(mouse.Clicks);
        Assert.Equal(0, mouse.X);

        engine.Profile = engine.Profile with { Output = OutputMode.PlayStation };
        Wait(s => s.Output == OutputMode.PlayStation);
        Wait(_ => source.Lights.LastOrDefault() == (1, new Rgb(1, 2, 3)) && source.Motion.Last() == (1, true));
    }

    [Fact]
    public void Failed_mode_change_is_shown_and_can_be_tried_again()
    {
        engine.Profile = new Profile { Output = OutputMode.Native };
        StartWithPad();
        Assert.DoesNotContain("hide:A", log);
        failHide = true;
        engine.Profile = new Profile();
        Wait(s => s.Problem != null);
        Assert.Equal((EngineState.Running, OutputMode.Native), (engine.Status.State, engine.Status.Output));
        failHide = false;
        engine.Profile = new Profile { Output = OutputMode.Native };
        engine.Profile = new Profile();
        Wait(s => s is { Output: OutputMode.Xbox, Problem: null });
    }

    [Fact]
    public void Rumble_stops_when_the_mode_changes()
    {
        StartWithPad();
        virtualPad!.Shake(200, 100);
        Wait(_ => source.Rumbles.LastOrDefault() == (200, 100));
        engine.Profile = new Profile { Output = OutputMode.PlayStation };
        Wait(_ => source.Rumbles.Last() == (0, 0));
    }

    [Fact]
    public void Running_rumble_follows_a_new_strength()
    {
        StartWithPad();
        virtualPad!.Shake(200, 100);
        Wait(_ => source.Rumbles.LastOrDefault() == (200, 100));
        engine.Profile = new Profile { Rumble = 50 };
        Wait(_ => source.Rumbles.Last() == (100, 50));
        engine.Profile = new Profile { Rumble = 0 };
        Wait(_ => source.Rumbles.Last() == (0, 0));
    }

    [Fact]
    public void Idle_bluetooth_controller_is_turned_off()
    {
        engine.IdleOff = TimeSpan.FromMilliseconds(150);
        StartWithPad();
        Wait(s => s.Pad == null);
        Assert.Equal([1u], source.TurnedOff);
    }

    [Fact]
    public void Controller_in_use_stays_on()
    {
        engine.IdleOff = TimeSpan.FromMilliseconds(150);
        StartWithPad();
        source.Do(s => s.Send(1, new PadState { Buttons = PadButtons.R1 }));
        Thread.Sleep(500);
        Assert.Empty(source.TurnedOff);
    }

    [Theory]
    [InlineData(true, true, 150)]  // charging
    [InlineData(false, false, 150)] // USB
    [InlineData(true, false, 0)]   // setting off
    public void Idle_controller_stays_on(bool bluetooth, bool charging, int ms)
    {
        engine.IdleOff = TimeSpan.FromMilliseconds(ms);
        source.Charging = charging;
        engine.Start();
        source.Do(s => s.Connect(Pad with { IsBluetooth = bluetooth }));
        Thread.Sleep(500);
        Assert.Empty(source.TurnedOff);
    }

    [Fact]
    public void Choosing_a_time_starts_counting_from_now()
    {
        StartWithPad();
        Thread.Sleep(500);
        engine.IdleOff = TimeSpan.FromMilliseconds(400);
        Thread.Sleep(150);
        Assert.Empty(source.TurnedOff);
        Wait(s => s.Pad == null);
    }

    [Fact]
    public void Time_until_idle_turn_off_shows_only_when_it_applies()
    {
        StartWithPad();
        Assert.Null(engine.Status.IdleLeft);
        engine.IdleOff = TimeSpan.FromMinutes(5);
        Wait(s => s.IdleLeft is { } left && left > TimeSpan.FromMinutes(4) && left <= TimeSpan.FromMinutes(5));
        source.Charging = true;
        Wait(s => s.IdleLeft == null);
    }

    [Fact]
    public void Light_is_sent_again_when_the_controller_is_ready()
    {
        StartWithPad();
        Wait(_ => !source.Lights.IsEmpty);
        var before = source.Lights.Count;
        source.Do(s => s.BecomeReady(1));
        Wait(_ => source.Lights.Count > before);
        Assert.Equal(source.Lights.First(), source.Lights.Last());
    }

    [Fact]
    public void Steady_light_is_repeated_now_and_then()
    {
        StartWithPad();
        Wait(_ => source.Lights.Count >= 3);
        Assert.Single(source.Lights.Distinct());
        Assert.InRange(source.Lights.Count, 3, 6);
    }

    [Fact]
    public void Disconnect_turns_the_controller_off()
    {
        StartWithPad();
        engine.Disconnect();
        Wait(s => s.Pad == null);
        Assert.Equal([1u], source.TurnedOff);
    }

    [Fact]
    public void Failed_disconnect_is_explained()
    {
        source.OffWorks = false;
        StartWithPad();
        engine.Disconnect();
        Wait(s => s.Problem != null);
        Assert.Contains("PS", engine.Status.Problem);
        Assert.NotNull(engine.Status.Pad);
    }

    [Fact]
    public void Failed_idle_turn_off_is_not_repeated_all_the_time()
    {
        source.OffWorks = false;
        engine.IdleOff = TimeSpan.FromMilliseconds(200);
        StartWithPad();
        Thread.Sleep(700);
        Assert.InRange(source.TurnedOff.Count, 1, 4);
        Assert.Null(engine.Status.Problem);
    }

    static readonly PadInfo Pad2 = new(2, "DualSense", "B", IsBluetooth: true) { Serial = "two" };

    void StartWithTwo()
    {
        StartWithPad();
        source.Do(s => s.Connect(Pad2));
        Wait(s => s.Players.Count == 2);
    }

    [Fact]
    public void Two_controllers_are_listed_with_what_they_press()
    {
        source.Battery = 40;
        StartWithTwo();
        Assert.Equal(Pad, engine.Status.Pad);
        source.Do(s => s.Send(2, new PadState { Buttons = PadButtons.Cross }));
        Wait(s => s.Players is [{ Number: 1, Pressed: false }, { Number: 2, Pressed: true, Battery: 40 }]);
        Assert.Equal(default, engine.Status.Input); // the first player's
        Assert.True(SpinWait.SpinUntil(() => submitted.Any(x => x.Buttons != 0), 2000));
    }

    [Fact]
    public void Only_the_first_player_moves_the_mouse()
    {
        engine.Profile = new Profile { Gyro = new() { Mode = GyroMode.Always } };
        StartWithTwo();
        Assert.DoesNotContain(source.Motion, m => m.Id == 2 && m.On);
        engine.SetNumber(2, 1);
        Wait(s => s.Pad == Pad2);
        Assert.Equal([(1u, true), (1u, false), (2u, true)], source.Motion);
    }

    [Fact]
    public void Chosen_numbers_are_told_and_come_back()
    {
        IReadOnlyDictionary<string, int>? chosen = null;
        engine.NumbersChosen += n => Volatile.Write(ref chosen, n);
        StartWithTwo();
        engine.SetNumber(2, 1);
        Assert.True(SpinWait.SpinUntil(() => Volatile.Read(ref chosen) != null, 2000));
        Assert.Equal((1, 2), (chosen!["two"], chosen["A"]));
        engine.Stop();
        engine.Start();
        source.Do(s => s.Connect(Pad));
        source.Do(s => s.Connect(Pad2));
        Wait(s => s.Players is [{ Pad.Id: 2, Connected: true }, { Pad.Id: 1, Connected: true }]);
    }

    [Fact]
    public void A_controller_in_use_keeps_its_number()
    {
        engine.PlayerNumbers = new Dictionary<string, int> { ["A"] = 2, ["two"] = 1 };
        StartWithPad();
        source.Do(s => s.Send(1, new PadState { Buttons = PadButtons.Cross }));
        source.Do(s => s.Send(1, default));
        source.Do(s => s.Connect(Pad2));
        Wait(s => s.Players.Count == 2);
        Thread.Sleep(60);
        Assert.Equal([1u, 2u], engine.Status.Players.Select(p => p.Pad.Id));
    }

    [Fact]
    public void Players_can_have_their_own_light()
    {
        engine.PlayerColors = new Dictionary<int, Rgb> { [2] = new(200, 0, 0) };
        engine.Profile = new Profile { Light = new() { Color = new(0, 0, 200), Brightness = 100 } };
        StartWithTwo();
        Assert.True(SpinWait.SpinUntil(() => source.Lights.Contains((1u, new Rgb(0, 0, 200))) && source.Lights.Contains((2u, new Rgb(200, 0, 0))), 2000));
        engine.SetNumber(2, 1);
        Assert.True(SpinWait.SpinUntil(() => source.Lights.Contains((1u, new Rgb(200, 0, 0))) && source.Lights.Contains((2u, new Rgb(0, 0, 200))), 2000));
    }

    [Fact]
    public void Disconnect_without_a_name_turns_all_off_and_with_one_only_that()
    {
        StartWithTwo();
        engine.Disconnect(2);
        Wait(s => s.Players is [{ Connected: true }, { Connected: false }]);
        source.Do(s => s.Connect(Pad2));
        Wait(s => s.Players is [_, { Connected: true }]);
        engine.Disconnect();
        Wait(s => s.Pad == null);
        Assert.Equal([2u, 1u, 2u], source.TurnedOff);
    }

    [Fact]
    public void Triggers_are_set_on_a_DualSense_and_loose_again_afterwards()
    {
        var gun = new TriggerSettings { Right = TriggerMode.Gun };
        StartWithPad();
        source.Do(s => s.Connect(Pad2 with { HasTriggers = true }));
        Wait(s => s.Players.Count == 2);
        engine.Profile = new Profile { Triggers = gun };
        Assert.True(SpinWait.SpinUntil(() => source.Triggers.Count == 1, 2000));
        source.Do(s => s.BecomeReady(2));
        Assert.True(SpinWait.SpinUntil(() => source.Triggers.Count == 2, 2000));
        engine.Profile = engine.Profile with { Output = OutputMode.Native };
        Assert.True(SpinWait.SpinUntil(() => source.Triggers.Count == 3, 2000));
        engine.Profile = engine.Profile with { Output = OutputMode.Xbox };
        Assert.True(SpinWait.SpinUntil(() => source.Triggers.Count == 4, 2000));
        engine.Stop();
        Assert.Equal([(2u, gun), (2u, gun), (2u, TriggerSettings.Off), (2u, gun), (2u, TriggerSettings.Off)], source.Triggers);
    }

    static readonly TriggerSettings Buzz = new() { Right = TriggerMode.Vibration, Strength = 100 };
    static readonly PadState Pulled = new() { RightTrigger = 32767 };

    [Fact]
    public void Trigger_effect_is_imitated_and_the_stronger_rumble_wins()
    {
        engine.Profile = new Profile { Rumble = 50, Triggers = Buzz };
        StartWithPad();
        source.Do(s => s.Send(1, Pulled));
        Wait(_ => source.Rumbles.LastOrDefault() == (85, 255));
        virtualPad!.Shake(200, 100);
        Wait(_ => source.Rumbles.Last() == (100, 255)); // the game's at half strength
        source.Do(s => s.Send(1, default));
        Wait(_ => source.Rumbles.Last() == (100, 50));
        Assert.Empty(source.Triggers);
    }

    [Fact]
    public void Imitated_trigger_effect_stops_with_the_mode_and_with_the_engine()
    {
        engine.Profile = new Profile { Triggers = Buzz };
        StartWithPad();
        source.Do(s => s.Send(1, Pulled));
        Wait(_ => source.Rumbles.LastOrDefault() == (85, 255));
        engine.Profile = engine.Profile with { Output = OutputMode.Native };
        Wait(_ => source.Rumbles.Last() == (0, 0));
        engine.Profile = engine.Profile with { Output = OutputMode.Xbox };
        Wait(_ => source.Rumbles.Last() == (85, 255)); // still held
        engine.Stop();
        Assert.Equal((0, 0), source.Rumbles.Last());
    }

    [Fact]
    public void A_real_adaptive_trigger_is_not_imitated_too()
    {
        engine.Profile = new Profile { Triggers = Buzz };
        engine.Start();
        source.Do(s => s.Connect(Pad with { HasTriggers = true }));
        source.Do(s => s.Send(1, Pulled));
        Wait(s => s.Input.RightTrigger > 0);
        Thread.Sleep(50);
        Assert.Empty(source.Rumbles);
    }

    [Fact]
    public void A_color_for_a_player_waits_until_several_play()
    {
        engine.PlayerColors = new Dictionary<int, Rgb> { [1] = new(200, 0, 0) };
        StartWithPad();
        Thread.Sleep(150);
        Assert.DoesNotContain((1u, new Rgb(200, 0, 0)), source.Lights);
        source.Do(s => s.Connect(Pad2));
        Assert.True(SpinWait.SpinUntil(() => source.Lights.Contains((1u, new Rgb(200, 0, 0))), 2000));
    }

    [Fact]
    public void A_player_can_have_an_own_profile()
    {
        var own = new Profile { Output = OutputMode.PlayStation, Buttons = ButtonMap.Default.With(PadInput.Cross, PadInput.Circle), Triggers = new() { Left = TriggerMode.Heavy } };
        engine.Start();
        source.Do(s => s.Connect(Pad with { HasTriggers = true }));
        source.Do(s => s.Connect(Pad2 with { HasTriggers = true }));
        Wait(s => s.Players.Count == 2);
        engine.PlayerProfiles = new Dictionary<int, Profile> { [2] = own };
        Assert.True(SpinWait.SpinUntil(() => source.Triggers.Count == 1, 2000));
        Assert.Equal((2u, own.Triggers), source.Triggers.Single()); // not on the first player's
        source.Do(s => s.Send(2, new PadState { Buttons = PadButtons.Cross }));
        Assert.True(SpinWait.SpinUntil(() => submitted.Any(x => x.Buttons == 0x2000), 2000));
        source.Do(s => s.Send(1, new PadState { Buttons = PadButtons.Cross }));
        Assert.True(SpinWait.SpinUntil(() => submitted.Any(x => x.Buttons == 0x1000), 2000));
        Wait(s => s.Players is [{ Mode: OutputMode.Xbox }, { Mode: OutputMode.PlayStation }]);
        Assert.Equal(OutputMode.PlayStation, engine.Status.For(2).Output);
        engine.SetNumber(2, 1); // the profile belongs to the number
        Assert.True(SpinWait.SpinUntil(() => source.Triggers.Contains((1u, own.Triggers)) && source.Triggers.Contains((2u, TriggerSettings.Off)), 2000));
    }

    [Fact]
    public void Nothing_is_sent_to_a_player_in_original_mode()
    {
        engine.Start();
        engine.PlayerProfiles = new Dictionary<int, Profile> { [2] = new() { Output = OutputMode.Native, Triggers = new() { Left = TriggerMode.Heavy } } };
        source.Do(s => s.Connect(Pad));
        source.Do(s => s.Connect(Pad2 with { HasTriggers = true }));
        Wait(s => s.Players is [_, { Mode: OutputMode.Native }]);
        Thread.Sleep(150);
        Assert.Contains(source.Lights, l => l.Item1 == 1);
        Assert.DoesNotContain(source.Lights, l => l.Item1 == 2);
        Assert.Empty(source.Triggers);
        engine.PlayerProfiles = new Dictionary<int, Profile>();
        Wait(s => s.Players is [_, { Mode: OutputMode.Xbox }]);
        Assert.True(SpinWait.SpinUntil(() => source.Lights.Any(l => l.Item1 == 2), 2000));
    }

    [Fact]
    public void Status_shows_the_watched_player()
    {
        StartWithTwo();
        source.Do(s => s.Send(2, new PadState { LeftX = 9 }));
        engine.Watch = 2;
        Wait(s => s.Input.LeftX == 9);
        source.Do(s => s.Send(1, new PadState { LeftX = 5 }));
        Thread.Sleep(50);
        Assert.Equal(9, engine.Status.Input.LeftX);
        engine.Watch = 1;
        Wait(s => s.Input.LeftX == 5);
    }

    [Fact]
    public void Every_player_shows_what_is_pressed()
    {
        StartWithTwo();
        source.Do(s => s.Send(2, new PadState { LeftX = 9 }));
        source.Do(s => s.Send(1, new PadState { RightX = 7 }));
        Wait(s => s.Players is [{ Input.RightX: 7 }, { Input.LeftX: 9 }]);
        source.Do(s => s.Send(2, default));
        Wait(s => s.Players is [{ Input.RightX: 7 }, { Input.LeftX: 0 }]);
    }

    [Fact]
    public void A_player_who_does_not_return_leaves_the_list()
    {
        StartWithTwo();
        source.Do(s => s.Lose(1));
        Wait(s => s.Pad == Pad2 && s.Players is [{ Number: 1, Connected: false }, { Number: 2 }]);
        Wait(s => s.Players is [{ Number: 2 }]);
    }

    sealed class FakeSource(ConcurrentQueue<string> log) : IPadSource
    {
        readonly ConcurrentQueue<Action<FakeSource>> todo = new();
        public int? Battery { get; set; }
        public event Action<PadInfo>? Connected;
        public event Action<uint>? Disconnected;
        public event Action<uint, PadState, ulong>? StateChanged;
        public event Action<string>? Problem { add { } remove { } }
        public event Action<uint, MotionSample>? Moved;
        public void Turn(uint id) => Moved?.Invoke(id, new(-1, 0, TimeSpan.FromMilliseconds(10)));
        public readonly ConcurrentQueue<(uint Id, bool On)> Motion = new();
        public void SetMotion(uint id, bool on) => Motion.Enqueue((id, on));
        public ulong NowNs { get; set; }
        public void Do(Action<FakeSource> action) => todo.Enqueue(action);
        public event Action<uint>? Ready;
        public void BecomeReady(uint id) => Ready?.Invoke(id);
        public void Connect(PadInfo pad) => Connected?.Invoke(pad);
        public void Lose(uint id) => Disconnected?.Invoke(id);
        public void Send(uint id, PadState state) => StateChanged?.Invoke(id, state, 0);
        public void Poll() { while (todo.TryDequeue(out var action)) action(this); }
        public readonly ConcurrentQueue<(byte Large, byte Small)> Rumbles = new();
        public void Rumble(uint id, byte large, byte small) => Rumbles.Enqueue((large, small));
        public int? BatteryPercent(uint id) => Battery;
        public readonly ConcurrentQueue<(uint Id, Rgb Color)> Lights = new();
        public volatile bool Charging, OffWorks = true;
        public bool IsCharging(uint id) => Charging;
        public readonly ConcurrentQueue<(uint Id, TriggerSettings What)> Triggers = new();
        public void SetTriggers(uint id, TriggerSettings triggers) => Triggers.Enqueue((id, triggers));
        public readonly ConcurrentQueue<uint> TurnedOff = new();
        public bool TurnOff(uint id)
        {
            TurnedOff.Enqueue(id);
            if (OffWorks) Do(s => s.Lose(id));
            return OffWorks;
        }
        public void SetLight(uint id, Rgb color) => Lights.Enqueue((id, color));
        public void Dispose() => log.Enqueue("source gone");
    }

    sealed class FakePad : IVirtualPad
    {
        readonly ConcurrentQueue<XboxState> submitted;
        public FakePad(ConcurrentQueue<XboxState> submitted, Action<FakePad> made)
        {
            this.submitted = submitted;
            made(this);
        }
        public event Action<byte, byte>? Rumble;
        public void Shake(byte large, byte small) => Rumble?.Invoke(large, small);
        public void Submit(in PadState state) => submitted.Enqueue(XboxMapper.Map(state));
        public void Dispose() { }
    }

    sealed class FakeHider(ConcurrentQueue<string> log, Func<bool> fail, Func<bool> failUnhide) : IDeviceHider
    {
        public void Hide(string id)
        {
            if (fail()) throw new HideFailedException("sibuk", new InvalidOperationException());
            log.Enqueue("hide:" + id);
        }
        public void Unhide(string id)
        {
            if (failUnhide()) throw new InvalidOperationException("sibuk");
            log.Enqueue("unhide:" + id);
        }
    }

    sealed class Resources(ConcurrentQueue<string> log) : IDisposable
    {
        public void Dispose() => log.Enqueue("resources gone");
    }
}
