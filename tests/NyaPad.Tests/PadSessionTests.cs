using NyaPad.Core;

namespace NyaPad.Tests;

public class PadSessionTests
{
    readonly List<string> log = [];
    readonly List<FakePad> pads = [];
    readonly FakeHider hider;
    readonly PadSession session;

    static readonly PadInfo A = new(1, "DS4", "A", IsBluetooth: true);
    static readonly PadInfo B = new(2, "DS4", "B", IsBluetooth: false);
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
