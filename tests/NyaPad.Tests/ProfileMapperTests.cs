using NyaPad.Core;

namespace NyaPad.Tests;

public class ProfileMapperTests
{
    static Profile Swap(params (PadInput From, PadInput? To)[] changes) =>
        new() { Buttons = changes.Aggregate(ButtonMap.Default, (m, c) => m.With(c.From, c.To)) };

    static PadState Press(PadButtons b) => new() { Buttons = b };
    static PadState Map(PadState s, Profile p) => ProfileMapper.Map(s, p);

    [Fact]
    public void Default_changes_nothing()
    {
        var s = new PadState((PadButtons)0xFFFF, -32768, 32767, 123, -5, 9000, 32767);
        Assert.Equal(s, Map(s, Profile.Default));
    }

    [Fact]
    public void Remapped_button_presses_only_its_target() =>
        Assert.Equal(Press(PadButtons.Circle), Map(Press(PadButtons.Cross), Swap((PadInput.Cross, PadInput.Circle))));

    [Fact]
    public void Two_buttons_can_trade_places()
    {
        var p = Swap((PadInput.Cross, PadInput.Circle), (PadInput.Circle, PadInput.Cross));
        Assert.Equal(Press(PadButtons.Circle), Map(Press(PadButtons.Cross), p));
        Assert.Equal(Press(PadButtons.Cross), Map(Press(PadButtons.Circle), p));
    }

    [Fact]
    public void Two_buttons_with_one_target_hold_it_together()
    {
        var p = Swap((PadInput.Square, PadInput.Cross));
        Assert.Equal(Press(PadButtons.Cross), Map(Press(PadButtons.Square | PadButtons.Cross), p));
        Assert.Equal(Press(PadButtons.Cross), Map(Press(PadButtons.Square), p));
    }

    [Fact]
    public void Switched_off_button_does_nothing() => Assert.Equal(default, Map(Press(PadButtons.Share), Swap((PadInput.Share, null))));

    [Fact]
    public void Trigger_to_trigger_keeps_its_strength() =>
        Assert.Equal(new PadState { RightTrigger = 9000 }, Map(new() { LeftTrigger = 9000 }, Swap((PadInput.L2, PadInput.R2))));

    [Theory]
    [InlineData(16000, false)]
    [InlineData(16384, true)]
    public void Trigger_to_button_presses_half_way(short trigger, bool pressed) =>
        Assert.Equal(Press(pressed ? PadButtons.Cross : 0), Map(new() { LeftTrigger = trigger }, Swap((PadInput.L2, PadInput.Cross))));

    [Fact]
    public void Button_to_trigger_pulls_it_fully() =>
        Assert.Equal(new PadState { LeftTrigger = 32767 }, Map(Press(PadButtons.L1), Swap((PadInput.L1, PadInput.L2))));

    static PadState Left(short x, short y, int deadZone, StickCurve curve = StickCurve.Linear) =>
        Map(new() { LeftX = x, LeftY = y, RightX = x }, new() { LeftStick = new() { DeadZone = deadZone, Curve = curve } });

    [Fact]
    public void Dead_zone_is_a_circle()
    {
        Assert.Equal(0, Left(6000, 0, 20).LeftX);
        Assert.Equal((0, 0), (Left(4500, 4500, 20).LeftX, Left(4500, 4500, 20).LeftY)); // 19.4 % away
        Assert.NotEqual(0, Left(5000, 5000, 20).LeftX);                                  // 21.6 % away
    }

    [Fact]
    public void Output_starts_at_zero_at_the_edge_of_the_dead_zone() => Assert.InRange(Left(6600, 0, 20).LeftX, 1, 200);

    [Theory]
    [InlineData(StickCurve.Linear)]
    [InlineData(StickCurve.Smooth)]
    [InlineData(StickCurve.Fast)]
    public void Full_stick_stays_full(StickCurve curve)
    {
        Assert.Equal(32767, Left(32767, 0, 20, curve).LeftX);
        Assert.InRange(Left(-32768, 0, 20, curve).LeftX, -32768, -32767);
        Assert.Equal(30000, Left(30000, 30000, 20, curve).LeftX); // corner, further out than full
    }

    [Fact]
    public void Curves_bend_the_middle_the_right_way()
    {
        Assert.InRange(Left(16384, 0, 0, StickCurve.Smooth).LeftX, 11500, 11700); // 0.5^1.5
        Assert.InRange(Left(16384, 0, 0, StickCurve.Fast).LeftX, 20100, 20250);   // 0.5^0.7
    }

    [Fact]
    public void Direction_is_kept()
    {
        var s = Left(12000, -6000, 15, StickCurve.Smooth);
        Assert.InRange((double)s.LeftX / s.LeftY, -2.01, -1.99);
    }

    [Fact]
    public void Each_stick_has_its_own_settings() => Assert.Equal(6000, Left(6000, 0, 20).RightX);

    [Theory]
    [InlineData(100, 200)]
    [InlineData(50, 100)]
    [InlineData(0, 0)]
    public void Rumble_is_scaled(int percent, byte expected) =>
        Assert.Equal(expected, ProfileMapper.Rumble(200, new() { Rumble = percent }));

    [Fact]
    public void Same_changes_are_equal()
    {
        Assert.Equal(Swap((PadInput.L1, null)), Swap((PadInput.L1, null)));
        Assert.NotEqual(Swap((PadInput.L1, null)), Profile.Default);
        Assert.Equal(Profile.Default, Swap((PadInput.L1, null), (PadInput.L1, PadInput.L1)));
    }
}
