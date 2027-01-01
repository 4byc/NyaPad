using NyaPad.Core;

namespace NyaPad.Tests;

public class IdleTests
{
    static readonly TimeSpan Limit = TimeSpan.FromMinutes(5);
    static TimeSpan Min(double m) => TimeSpan.FromMinutes(m);

    [Fact]
    public void Untouched_controller_is_idle_after_the_limit()
    {
        var w = new IdleWatch(Min(1));
        Assert.False(w.IsIdle(Min(5.9), Limit));
        Assert.True(w.IsIdle(Min(6), Limit));
    }

    [Fact]
    public void A_press_starts_the_time_again_when_it_ends()
    {
        var w = new IdleWatch(default);
        w.See(new PadState { Buttons = PadButtons.Cross }, Min(1));
        w.See(default, Min(2));
        Assert.False(w.IsIdle(Min(6.9), Limit));
        Assert.True(w.IsIdle(Min(7), Limit));
    }

    public static TheoryData<PadState> Held => new()
    {
        new PadState { Buttons = PadButtons.L1 },
        new PadState { RightTrigger = 20000 },
        new PadState { LeftY = short.MinValue },
        new PadState { RightX = 20000 },
        new PadState { Touch = new(true, 0.5f, 0.5f) },
    };

    [Theory]
    [MemberData(nameof(Held))]
    public void Something_held_is_never_idle(PadState held)
    {
        var w = new IdleWatch(default);
        w.See(held, Min(1));
        Assert.False(w.IsIdle(Min(60), Limit));
    }

    [Fact]
    public void A_trembling_or_drifting_stick_does_not_count()
    {
        var w = new IdleWatch(default);
        for (var i = 0; i < 300; i++) w.See(new PadState { LeftX = (short)(2000 + i % 2 * 600), RightY = -900 }, Min(i / 60.0));
        Assert.True(w.IsIdle(Min(5), Limit));
    }

    [Fact]
    public void A_small_but_real_stick_move_counts()
    {
        var w = new IdleWatch(default);
        w.See(new PadState { LeftX = 6000 }, Min(3));
        Assert.False(w.IsIdle(Min(6), Limit));
    }

    [Fact]
    public void Time_left_counts_down_but_not_while_something_is_held()
    {
        var w = new IdleWatch(default);
        Assert.Equal(Min(3), w.Left(Min(2), Limit));
        Assert.Equal(default, w.Left(Min(9), Limit));
        w.See(new PadState { Buttons = PadButtons.Cross }, Min(1));
        Assert.Equal(Limit, w.Left(Min(3), Limit));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(0x11, true)]
    [InlineData(0x19, true)]
    [InlineData(0x1A, false)]
    [InlineData(0x31, true)] // DualSense
    public void Full_bluetooth_reports_are_recognised(byte id, bool full) => Assert.Equal(full, BluetoothReport.IsFull(id));

    [Theory]
    [InlineData("a4-ae-12-01-02-ff", 0xA4AE120102FFul)]
    [InlineData("A4:AE:12:01:02:FF", 0xA4AE120102FFul)]
    [InlineData("a4ae120102ff", 0xA4AE120102FFul)]
    [InlineData("00-00-00-00-00-00", null)]
    [InlineData("a4-ae-12", null)]
    [InlineData("not an address", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Bluetooth_address_is_read_from_the_serial(string? serial, ulong? address) =>
        Assert.Equal(address, BluetoothAddress.Parse(serial));
}
