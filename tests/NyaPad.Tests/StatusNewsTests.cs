using NyaPad.Core;

namespace NyaPad.Tests;

public class StatusNewsTests
{
    static readonly PlayerStatus One = new(1, new PadInfo(1, "DualShock 4", "A", true), true, true, 80);
    static readonly PlayerStatus Two = new(2, new PadInfo(2, "DualSense", "B", true), true, true, 60);

    static EngineStatus With(params PlayerStatus[] players) => new(EngineState.Running) { Players = players };

    static string[] News(EngineStatus a, EngineStatus b) => [.. StatusNews.Between(a, b)];

    [Fact]
    public void Coming_and_going_is_said_with_number_and_name()
    {
        Assert.Equal(["P2 DualSense connected"], News(With(One), With(One, Two)));
        Assert.Equal(["P2 DualSense disconnected"], News(With(One, Two), With(One, Two with { Connected = false })));
        Assert.Equal(["P2 DualSense connected"], News(With(One, Two with { Connected = false }), With(One, Two)));
        Assert.Empty(News(With(One, Two with { Connected = false }), With(One))); // it was said already
    }

    [Fact]
    public void A_new_number_is_said() =>
        Assert.Equal(["DualSense is P1 now", "DualShock 4 is P2 now"], News(With(One, Two), With(Two with { Number = 1 }, One with { Number = 2 })));

    [Fact]
    public void Low_battery_is_said_once_and_not_while_charging()
    {
        var low = One with { Battery = 15 };
        Assert.Equal(["P1 DualShock 4: battery 15%"], News(With(One), With(low)));
        Assert.Empty(News(With(low), With(low with { Battery = 14 })));
        Assert.Empty(News(With(One), With(low with { Charging = true })));
    }

    [Fact]
    public void A_problem_is_read_out()
    {
        Assert.Equal(["Oh no"], News(With(One), With(One) with { Problem = "Oh no" }));
        Assert.Empty(News(With(One) with { Problem = "Oh no" }, With(One)));
    }

    [Fact]
    public void Pressing_buttons_says_nothing() => Assert.Empty(News(With(One), With(One with { Pressed = true, Input = new PadState { LeftX = 5 } })));
}
