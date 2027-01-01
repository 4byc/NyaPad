using NyaPad.Core;

namespace NyaPad.Tests;

public class NyaMoodTests
{
    static readonly PadInfo Pad = new(1, "DS4", "A", IsBluetooth: true);
    static readonly EngineStatus Ready = new(EngineState.Running, Pad: Pad, Battery: 80);

    public static TheoryData<EngineStatus, Mood> Cases => new()
    {
        { new EngineStatus(EngineState.DriverMissing, MissingDriver: Driver.HidHide), Mood.Panic },
        { new EngineStatus(EngineState.Failed, Error: "x"), Mood.Panic },
        { new EngineStatus(EngineState.Failed, Error: "x", Battery: 5), Mood.Panic },
        { Ready with { Conflicts = ["DS4Windows"] }, Mood.Worried },
        { Ready with { Conflicts = [ConflictCheck.Steam] }, Mood.Happy },
        { Ready with { Conflicts = [ConflictCheck.Steam, "DSX"] }, Mood.Worried },
        { Ready with { Problem = "x" }, Mood.Worried },
        { Ready with { Battery = 15 }, Mood.Worried },
        { Ready with { Battery = 16 }, Mood.Happy },
        { Ready with { Battery = null }, Mood.Happy },
        { new EngineStatus(EngineState.Running), Mood.Unsure },
        { new EngineStatus(EngineState.Running, WaitingForReturn: true), Mood.Unsure },
        { new EngineStatus(EngineState.Stopped), Mood.Unsure },
        { new EngineStatus(EngineState.Starting), Mood.Busy },
    };

    [Theory, MemberData(nameof(Cases))]
    public void Mood_follows_the_worst_news(EngineStatus status, Mood mood) => Assert.Equal(mood, NyaMood.For(status));

    [Theory, MemberData(nameof(Cases))]
    public void Nya_always_says_something(EngineStatus status, Mood mood)
    {
        _ = mood;
        Assert.NotEmpty(NyaMood.Say(status));
    }

    [Fact]
    public void Low_battery_is_mentioned() => Assert.Contains("15%", NyaMood.Say(Ready with { Battery = 15 }));

    [Fact]
    public void Missing_driver_is_named() =>
        Assert.Contains("HidHide", NyaMood.Say(new EngineStatus(EngineState.DriverMissing, MissingDriver: Driver.HidHide)));

    [Fact]
    public void Nya_does_not_claim_a_hidden_controller_is_back()
    {
        var failed = new EngineStatus(EngineState.Failed, Error: "x");
        Assert.Contains("gave your controller back", NyaMood.Say(failed));
        Assert.DoesNotContain("gave your controller back", NyaMood.Say(failed with { RestoreFailed = true }));
    }
}
