using NyaPad.Core;

namespace NyaPad.Tests;

public class PadSessionTests
{
    readonly List<string> log = [];
    readonly List<FakePad> pads = [];
    readonly FakeHider hider;
    readonly PadSession session;

    static readonly PadInfo A = new(1, "DS4", "A", IsBluetooth: true) { Serial = "same" };
    static readonly PadInfo B = new(2, "DS4", "B", IsBluetooth: false) { Serial = "same" };
    static readonly PadState CrossDown = new() { Buttons = PadButtons.Cross };

    public PadSessionTests()
    {
        hider = new FakeHider(log);
        session = new PadSession(mode =>
        {
            log.Add(mode == OutputMode.Xbox ? "create" : "create:" + mode);
            var pad = new FakePad(log);
            pads.Add(pad);
            return pad;
        }, hider, TimeSpan.FromSeconds(60));
    }

    [Fact]
    public void Connect_hides_device_before_creating_virtual_pad()
    {
        session.OnConnected(A);
        Assert.Equal(["hide:A", "create"], log);
        Assert.Equal(1u, session.ActiveId);
        Assert.True(session.HasVirtualPad);
    }

    [Fact]
    public void Hide_failure_creates_no_virtual_pad()
    {
        hider.FailHide = true;
        Assert.Throws<InvalidOperationException>(() => session.OnConnected(A));
        Assert.False(session.HasVirtualPad);
        Assert.Null(session.ActiveId);
    }

    [Fact]
    public void State_is_mapped_and_submitted()
    {
        session.OnConnected(A);
        session.OnState(1, CrossDown);
        Assert.Equal(0x1000, pads[0].Sent[^1].Buttons);
    }

    [Fact]
    public void Second_connection_is_hidden_but_ignored()
    {
        session.OnConnected(A);
        session.OnConnected(B);
        session.OnState(2, CrossDown);
        Assert.Equal(["hide:A", "create", "hide:B"], log);
        Assert.DoesNotContain(pads[0].Sent, s => s.Buttons != 0);
    }

    [Fact]
    public void Losing_active_pad_promotes_the_other()
    {
        session.OnConnected(A);
        session.OnConnected(B);
        session.OnState(1, CrossDown);
        session.OnDisconnected(1, TimeSpan.Zero);

        Assert.Equal(2u, session.ActiveId);
        Assert.Equal(default, pads[0].Sent[^1]);
        session.OnState(2, CrossDown);
        Assert.Equal(0x1000, pads[0].Sent[^1].Buttons);

        session.Tick(TimeSpan.FromSeconds(61));
        Assert.True(session.HasVirtualPad);
        Assert.Single(pads);
    }

    [Fact]
    public void Losing_the_spare_pad_does_not_touch_the_active_one()
    {
        session.OnConnected(A);
        session.OnConnected(B);
        session.OnState(1, CrossDown);
        session.OnDisconnected(2, TimeSpan.Zero);
        session.Tick(TimeSpan.FromSeconds(61));
        Assert.Equal(1u, session.ActiveId);
        Assert.Equal(0x1000, pads[0].Sent[^1].Buttons);
        Assert.False(pads[0].Disposed);
    }

    [Fact]
    public void Disconnect_releases_all_buttons()
    {
        session.OnConnected(A);
        session.OnState(1, CrossDown);
        session.OnDisconnected(1, TimeSpan.Zero);
        Assert.Equal(default, pads[0].Sent[^1]);
        Assert.Null(session.ActiveId);
    }

    [Fact]
    public void Virtual_pad_survives_59s_and_goes_at_60s()
    {
        session.OnConnected(A);
        session.OnDisconnected(1, TimeSpan.Zero);
        session.Tick(TimeSpan.FromSeconds(59));
        Assert.True(session.HasVirtualPad);
        session.Tick(TimeSpan.FromSeconds(60));
        Assert.False(session.HasVirtualPad);
        Assert.True(pads[0].Disposed);
    }

    [Fact]
    public void Reconnect_within_keepalive_reuses_virtual_pad()
    {
        session.OnConnected(A);
        session.OnDisconnected(1, TimeSpan.Zero);
        session.OnConnected(A with { Id = 7 });
        session.Tick(TimeSpan.FromSeconds(120));
        session.OnState(7, CrossDown);
        Assert.Single(pads);
        Assert.Equal(0x1000, pads[0].Sent[^1].Buttons);
    }

    [Fact]
    public void Dispose_unhides_everything_it_hid()
    {
        session.OnConnected(A);
        session.OnConnected(B);
        session.OnDisconnected(1, TimeSpan.Zero);
        log.Clear();
        session.Dispose();
        Assert.Equal(["remove", "unhide:A", "unhide:B"], log);
        Assert.True(pads[0].Disposed);
    }

    [Fact]
    public void Dispose_still_unhides_the_rest_when_one_fails()
    {
        session.OnConnected(A);
        session.OnConnected(B);
        hider.FailUnhide = "A";
        Assert.ThrowsAny<AggregateException>(session.Dispose);
        Assert.Contains("unhide:B", log);
    }

    [Fact]
    public void Dispose_unhides_even_when_the_virtual_pad_fails()
    {
        session.OnConnected(A);
        pads[0].FailDispose = true;
        Assert.ThrowsAny<AggregateException>(session.Dispose);
        Assert.Contains("unhide:A", log);
    }

    [Fact]
    public void Rumble_goes_to_active_pad_on_the_next_tick()
    {
        var got = new List<(uint, byte, byte)>();
        session.RumbleRequested += (id, large, small) => got.Add((id, large, small));
        session.OnConnected(A);
        pads[0].RaiseRumble(200, 10);
        Assert.Empty(got); // comes from another thread, so it must wait for the session's own thread
        session.Tick(TimeSpan.Zero);
        session.Tick(TimeSpan.Zero);
        Assert.Equal([(1u, (byte)200, (byte)10)], got);
    }

    [Fact]
    public void Rumble_from_before_a_mode_change_is_dropped()
    {
        var got = 0;
        session.RumbleRequested += (_, _, _) => got++;
        session.OnConnected(A);
        pads[0].RaiseRumble(200, 10);
        session.SetMode(OutputMode.Native);
        session.Tick(TimeSpan.Zero);
        Assert.Equal(0, got);
    }

    [Fact]
    public void Rumble_without_active_pad_is_dropped()
    {
        var got = 0;
        session.RumbleRequested += (_, _, _) => got++;
        session.OnConnected(A);
        session.OnDisconnected(1, TimeSpan.Zero);
        pads[0].RaiseRumble(200, 10);
        session.Tick(TimeSpan.Zero);
        session.OnConnected(A with { Id = 7 });
        session.Tick(TimeSpan.Zero);
        Assert.Equal(0, got);
    }

    [Fact]
    public void Changing_the_virtual_pad_keeps_the_real_one_hidden()
    {
        session.OnConnected(A);
        log.Clear();
        session.SetMode(OutputMode.PlayStation);
        Assert.Equal(["remove", "create:PlayStation"], log);
        session.OnState(1, CrossDown);
        Assert.Equal(0x1000, pads[1].Sent[^1].Buttons);
    }

    [Fact]
    public void Native_removes_the_virtual_pad_before_showing_the_real_ones()
    {
        session.OnConnected(A);
        session.OnConnected(B);
        log.Clear();
        session.SetMode(OutputMode.Native);
        Assert.Equal(["remove", "unhide:A", "unhide:B"], log);
        Assert.Equal(1u, session.ActiveId);
        Assert.False(session.HasVirtualPad);
    }

    [Fact]
    public void Leaving_native_hides_the_real_ones_before_creating_a_virtual_pad()
    {
        session.SetMode(OutputMode.Native);
        session.OnConnected(A);
        session.OnConnected(B);
        Assert.Empty(log);
        session.SetMode(OutputMode.Xbox);
        Assert.Equal(["hide:A", "hide:B", "create"], log);
    }

    [Fact]
    public void Mode_chosen_without_a_controller_counts_for_the_next_one()
    {
        session.SetMode(OutputMode.PlayStation);
        Assert.Empty(log);
        session.OnConnected(A);
        Assert.Equal(["hide:A", "create:PlayStation"], log);
    }

    [Fact]
    public void Mode_changed_while_waiting_for_the_controller_to_return()
    {
        session.OnConnected(A);
        session.OnDisconnected(1, TimeSpan.Zero);
        session.SetMode(OutputMode.PlayStation);
        Assert.False(session.HasVirtualPad);
        session.OnConnected(A with { Id = 7 });
        Assert.Equal(["hide:A", "create", "remove", "create:PlayStation"], log);
    }

    [Fact]
    public void Same_mode_changes_nothing()
    {
        session.OnConnected(A);
        log.Clear();
        session.SetMode(OutputMode.Xbox);
        Assert.Empty(log);
    }

    [Fact]
    public void Leaving_native_stays_native_when_hiding_fails()
    {
        session.SetMode(OutputMode.Native);
        session.OnConnected(A);
        hider.FailHide = true;
        Assert.Throws<HideFailedException>(() => session.SetMode(OutputMode.Xbox));
        Assert.Equal(OutputMode.Native, session.Mode);
        Assert.False(session.HasVirtualPad);
        hider.FailHide = false;
        session.SetMode(OutputMode.Xbox);
        Assert.Equal(["hide:A", "create"], log);
    }

    [Fact]
    public void Leaving_native_shows_the_first_again_when_the_second_cannot_be_hidden()
    {
        session.SetMode(OutputMode.Native);
        session.OnConnected(A);
        session.OnConnected(B);
        hider.FailOne = "B";
        Assert.Throws<HideFailedException>(() => session.SetMode(OutputMode.Xbox));
        Assert.Equal(["hide:A", "unhide:A"], log);
    }

    [Fact]
    public void Going_native_keeps_the_old_mode_working_when_showing_fails()
    {
        session.OnConnected(A);
        session.OnConnected(B);
        hider.FailUnhide = "B";
        log.Clear();
        Assert.Throws<HideFailedException>(() => session.SetMode(OutputMode.Native));
        Assert.Equal(["remove", "unhide:A", "hide:A", "create"], log);
        Assert.Equal(OutputMode.Xbox, session.Mode);
    }

    static PadInfo P(uint id) => new(id, "DS4", "D" + id, IsBluetooth: true) { Serial = "serial" + id };

    string Numbers => string.Join(" ", session.Players.Select(p => $"{p.Number}:{p.Active?.ToString() ?? "-"}{(p.Plays ? "" : "x")}"));

    [Fact]
    public void Every_controller_is_its_own_player()
    {
        session.OnConnected(P(1));
        session.OnConnected(P(2));
        session.OnState(2, CrossDown);
        Assert.Equal("1:1 2:2", Numbers);
        Assert.DoesNotContain(pads[0].Sent, s => s.Buttons != 0);
        Assert.Equal(0x1000, pads[1].Sent[^1].Buttons);
        Assert.Equal(["hide:D1", "create", "hide:D2", "create"], log);
    }

    [Fact]
    public void Rumble_reaches_the_player_it_was_meant_for()
    {
        var got = new List<(uint, byte, byte)>();
        session.RumbleRequested += (id, large, small) => got.Add((id, large, small));
        session.OnConnected(P(1));
        session.OnConnected(P(2));
        pads[1].RaiseRumble(9, 8);
        session.Tick(TimeSpan.Zero);
        Assert.Equal([(2u, (byte)9, (byte)8)], got);
    }

    [Fact]
    public void A_lost_player_gets_the_same_number_back()
    {
        session.OnConnected(P(1));
        session.OnConnected(P(2));
        session.OnDisconnected(1, TimeSpan.Zero);
        session.OnDisconnected(2, TimeSpan.Zero);
        session.OnConnected(P(2) with { Id = 12 });
        session.OnConnected(P(1) with { Id = 11 });
        Assert.Equal("1:11 2:12", Numbers);
        Assert.Equal(2, pads.Count);
    }

    [Fact]
    public void A_new_controller_does_not_take_a_number_while_others_play()
    {
        session.OnConnected(P(1));
        session.OnConnected(P(2));
        session.OnDisconnected(1, TimeSpan.Zero);
        session.OnConnected(P(3));
        Assert.Equal("1:- 2:2 3:3", Numbers);
        session.Tick(TimeSpan.FromSeconds(60));
        Assert.Equal("2:2 3:3", Numbers);
        session.OnConnected(P(4));
        Assert.Equal("1:4 2:2 3:3", Numbers);
    }

    [Fact]
    public void Another_controller_continues_the_game_when_nobody_is_left()
    {
        session.OnConnected(P(1));
        session.OnDisconnected(1, TimeSpan.Zero);
        session.OnConnected(P(2));
        Assert.Equal("1:2", Numbers);
        Assert.Single(pads);
    }

    [Fact]
    public void Players_swap_numbers_without_a_new_virtual_pad()
    {
        session.OnConnected(P(1));
        session.OnConnected(P(2));
        session.OnState(1, CrossDown);
        Assert.True(session.Swap(2, 1));
        Assert.Equal("1:2 2:1", Numbers);
        Assert.Equal(2, pads.Count);
        Assert.Equal(default, pads[0].Sent[^1]);
        session.OnState(2, CrossDown);
        Assert.Equal(0x1000, pads[0].Sent[^1].Buttons);
        Assert.False(session.Swap(1, 3));
        Assert.False(session.Swap(1, 1));
    }

    void Connect(params uint[] ids)
    {
        foreach (var id in ids)
        {
            session.OnConnected(P(id));
            session.Settle(_ => true);
        }
    }

    [Theory]
    [InlineData(1, 2, 3)]
    [InlineData(1, 3, 2)]
    [InlineData(2, 1, 3)]
    [InlineData(2, 3, 1)]
    [InlineData(3, 1, 2)]
    [InlineData(3, 2, 1)]
    public void Remembered_numbers_come_back_in_any_order(uint a, uint b, uint c)
    {
        session.Numbers = new Dictionary<string, int> { [P(1).Key] = 2, [P(2).Key] = 3, [P(3).Key] = 1 };
        Connect(a, b, c);
        Assert.Equal("1:3 2:1 3:2", Numbers);
        Assert.Equal(3, pads.Count);
    }

    [Fact]
    public void Alone_it_is_player_one_whatever_it_was()
    {
        session.Numbers = new Dictionary<string, int> { [P(1).Key] = 2 };
        Connect(1);
        Assert.Equal("1:1", Numbers);
    }

    [Fact]
    public void Nobody_changes_places_while_playing()
    {
        session.Numbers = new Dictionary<string, int> { [P(1).Key] = 2, [P(2).Key] = 1 };
        session.OnConnected(P(1));
        session.OnConnected(P(2));
        session.Settle(id => id == 2);
        Assert.Equal("1:1 2:2", Numbers);
    }

    [Fact]
    public void A_remembered_number_that_is_free_is_used_again()
    {
        session.Numbers = new Dictionary<string, int> { [P(1).Key] = 1, [P(2).Key] = 2, [P(3).Key] = 3 };
        Connect(1, 2, 3);
        session.OnDisconnected(1, default);
        session.OnDisconnected(2, default);
        session.Tick(TimeSpan.FromSeconds(60));
        session.OnConnected(P(2));
        Assert.Equal("2:2 3:3", Numbers);
    }

    [Fact]
    public void Impossible_remembered_numbers_are_ignored()
    {
        session.Numbers = new Dictionary<string, int> { [P(1).Key] = 0, [P(2).Key] = -4, [P(3).Key] = 99 };
        Connect(1, 2, 3);
        Assert.Equal("1:1 2:2 3:3", Numbers);
    }

    [Fact]
    public void Choosing_numbers_keeps_the_others_unless_they_clash()
    {
        session.OnConnected(P(1));
        session.OnConnected(P(2));
        var known = PlayerNumbers.Remember(new Dictionary<string, int> { ["old"] = 2, ["third"] = 3, [P(1).Key] = 5 }, session.Players);
        Assert.Equal([(P(1).Key, 1), (P(2).Key, 2), ("third", 3)], known.Select(n => (n.Key, n.Value)).OrderBy(n => n.Value));
    }

    [Fact]
    public void Xbox_mode_has_four_players_and_the_next_one_gets_a_free_place()
    {
        for (uint i = 1; i <= 5; i++) session.OnConnected(P(i));
        Assert.Equal("1:1 2:2 3:3 4:4 5:5x", Numbers);
        Assert.Equal(4, pads.Count);
        Assert.Contains("hide:D5", log);
        session.OnState(5, CrossDown);
        session.OnDisconnected(2, TimeSpan.Zero);
        session.Tick(TimeSpan.FromSeconds(60));
        Assert.Equal("1:1 3:3 4:4 5:5", Numbers); // the number and its settings stay
        session.OnState(5, CrossDown);
        Assert.Equal(0x1000, pads[4].Sent[^1].Buttons);
    }

    static Dictionary<int, OutputMode> Own(params (int Number, OutputMode Mode)[] modes) => modes.ToDictionary(m => m.Number, m => m.Mode);

    [Fact]
    public void Players_can_have_different_modes()
    {
        session.SetModes(OutputMode.PlayStation, Own((3, OutputMode.Xbox)));
        for (uint i = 1; i <= 3; i++) session.OnConnected(P(i));
        Assert.Equal(["create:PlayStation", "create:PlayStation", "create"], log.Where(l => l.StartsWith("create")));
        log.Clear();
        session.SetModes(OutputMode.PlayStation, Own((3, OutputMode.Xbox), (2, OutputMode.Xbox)));
        Assert.Equal(["create"], log.Where(l => l.StartsWith("create"))); // the others keep theirs
        Assert.Equal([false, true, false, false], pads.Select(p => p.Disposed));
    }

    [Fact]
    public void One_player_can_use_the_real_controller()
    {
        session.OnConnected(P(1));
        session.OnConnected(P(2));
        log.Clear();
        session.SetModes(OutputMode.Xbox, Own((2, OutputMode.Native)));
        Assert.Contains("unhide:D2", log);
        Assert.DoesNotContain("unhide:D1", log);
        Assert.Equal([false, true], pads.Select(p => p.Disposed));
        session.OnDisconnected(2, TimeSpan.Zero);
        session.OnConnected(P(2));
        Assert.DoesNotContain("hide:D2", log);
        session.SetModes(OutputMode.Xbox, Own());
        Assert.Equal("hide:D2", log[^2]); // before its virtual one appears
        Assert.Equal("create", log[^1]);
    }

    [Fact]
    public void Swapping_with_a_real_controller_hides_one_and_shows_the_other()
    {
        session.SetModes(OutputMode.Xbox, Own((2, OutputMode.Native)));
        session.OnConnected(P(1));
        session.OnConnected(P(2));
        log.Clear();
        Assert.True(session.Swap(1, 2));
        Assert.Equal(["hide:D2", "unhide:D1"], log.Where(l => l.Contains("hide")));
        Assert.Single(pads);
        session.OnState(2, CrossDown);
        Assert.Equal(0x1000, pads[0].Sent[^1].Buttons);
    }

    [Fact]
    public void A_swap_that_cannot_hide_changes_nothing()
    {
        session.SetModes(OutputMode.Xbox, Own((2, OutputMode.Native)));
        session.OnConnected(P(1));
        session.OnConnected(P(2));
        hider.FailHide = true;
        Assert.Throws<HideFailedException>(() => session.Swap(1, 2));
        Assert.Equal("1:1 2:2", Numbers);
        session.OnState(1, CrossDown);
        Assert.Equal(0x1000, pads[0].Sent[^1].Buttons);
    }

    [Fact]
    public void A_waiting_real_controller_is_hidden_when_its_number_gets_a_virtual_one()
    {
        session.OnConnected(P(1));
        session.OnConnected(P(2));
        session.OnDisconnected(2, TimeSpan.Zero);
        session.SetModes(OutputMode.Xbox, Own((2, OutputMode.Native)));
        session.OnConnected(P(2)); // was hidden when it left, and games must see it now
        Assert.Equal("unhide:D2", log.Last(l => l.EndsWith("hide:D2")));
    }

    [Fact]
    public void PlayStation_mode_has_eight_players()
    {
        for (uint i = 1; i <= 9; i++) session.OnConnected(P(i));
        session.SetMode(OutputMode.PlayStation);
        Assert.Equal("1:1 2:2 3:3 4:4 5:5 6:6 7:7 8:8 9:9x", Numbers);
        session.SetMode(OutputMode.Xbox);
        Assert.Equal(4, pads.Count(p => !p.Disposed));
        session.SetMode(OutputMode.Native);
        Assert.Equal(0, pads.Count(p => !p.Disposed));
        Assert.DoesNotContain("x", Numbers);
    }

    [Fact]
    public void All_virtual_pads_go_before_any_real_one_shows()
    {
        session.OnConnected(P(1));
        session.OnConnected(P(2));
        pads[0].FailDispose = true;
        log.Clear();
        Assert.ThrowsAny<AggregateException>(session.Dispose);
        Assert.Equal(["remove", "unhide:D1", "unhide:D2"], log);
    }

    sealed class FakePad(List<string> log) : IVirtualPad
    {
        public List<XboxState> Sent { get; } = [];
        public bool Disposed { get; private set; }
        public event Action<byte, byte>? Rumble;
        public void Submit(in PadState state) => Sent.Add(XboxMapper.Map(state));
        public void RaiseRumble(byte large, byte small) => Rumble?.Invoke(large, small);
        public bool FailDispose { get; set; }

        public void Dispose()
        {
            if (FailDispose) throw new InvalidOperationException("bus gone");
            log.Add("remove");
            Disposed = true;
        }
    }

    sealed class FakeHider(List<string> log) : IDeviceHider
    {
        public bool FailHide { get; set; }
        public string? FailUnhide { get; set; }
        public string? FailOne { get; set; }

        public void Hide(string id)
        {
            if (FailHide || FailOne == id) throw new InvalidOperationException("denied");
            log.Add("hide:" + id);
        }

        public void Unhide(string id)
        {
            if (FailUnhide == id) throw new InvalidOperationException("denied");
            log.Add("unhide:" + id);
        }
    }
}
