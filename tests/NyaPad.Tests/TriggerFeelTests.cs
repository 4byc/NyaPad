using NyaPad.Core;

namespace NyaPad.Tests;

public class TriggerFeelTests
{
    readonly TriggerFeel feel = new();

    (int, int) At(int ms, short left, short right, TriggerSettings t)
    {
        var (large, small) = feel.Update(new PadState { LeftTrigger = left, RightTrigger = right }, t, TimeSpan.FromMilliseconds(ms));
        return (large, small);
    }

    static readonly TriggerSettings Gun = new() { Right = TriggerMode.Gun, Strength = 100 };
    static readonly TriggerSettings Buzz = new() { Left = TriggerMode.Vibration, Strength = 100 };

    [Fact]
    public void Gun_kicks_once_per_pull()
    {
        Assert.Equal((0, 0), At(0, 0, 9000, Gun)); // not far enough
        Assert.Equal((255, 255), At(10, 0, 20000, Gun));
        Assert.Equal((255, 255), At(60, 0, 32767, Gun));
        Assert.Equal((0, 0), At(200, 0, 32767, Gun)); // still held
        Assert.Equal((0, 0), At(210, 0, 9000, Gun));
        Assert.Equal((0, 0), At(220, 0, 20000, Gun)); // never let go far enough
        Assert.Equal((0, 0), At(230, 0, 0, Gun));
        Assert.Equal((255, 255), At(240, 0, 20000, Gun));
    }

    [Fact]
    public void Vibration_lasts_while_the_trigger_is_held()
    {
        Assert.Equal((0, 0), At(0, 3000, 0, Buzz));
        Assert.Equal((85, 255), At(10, 15000, 0, Buzz));
        Assert.Equal((85, 255), At(5000, 15000, 0, Buzz));
        Assert.Equal((0, 0), At(5010, 0, 0, Buzz));
    }

    [Fact]
    public void Strength_makes_it_weaker() => Assert.Equal((127, 127), At(0, 0, 32767, Gun with { Strength = 50 }));

    [Fact]
    public void Each_trigger_has_its_own_effect()
    {
        Assert.Equal((0, 0), At(0, 32767, 0, Gun));
        Assert.Equal((0, 0), At(10, 0, 32767, Buzz));
        var both = Gun with { Left = TriggerMode.Vibration };
        Assert.Equal((85, 255), At(20, 32767, 32767, both)); // the right one was held already
        At(30, 32767, 0, both);
        Assert.Equal((255, 255), At(40, 32767, 32767, both));
        Assert.Equal((85, 255), At(400, 32767, 32767, both));
    }

    [Fact]
    public void Choosing_gun_while_the_trigger_is_held_does_not_kick()
    {
        At(0, 0, 32767, TriggerSettings.Off);
        Assert.Equal((0, 0), At(10, 0, 32767, Gun));
    }

    [Theory]
    [InlineData(TriggerMode.Normal)]
    [InlineData(TriggerMode.Heavy)]
    public void Others_do_nothing(TriggerMode mode) => Assert.Equal((0, 0), At(0, 32767, 32767, new() { Left = mode, Right = mode, Strength = 100 }));
}
