using NyaPad.Core;

namespace NyaPad.Tests;

public class EngineAlertTests
{
    static readonly EngineStatus Running = new(EngineState.Running), Failed = new(EngineState.Failed, Error: "x");

    [Fact]
    public void Failure_is_announced_once()
    {
        var alert = new EngineAlert();
        Assert.Null(alert.Next(Running));
        Assert.NotNull(alert.Next(Failed));
        Assert.Null(alert.Next(Failed));
    }

    [Fact]
    public void Failing_again_later_is_announced_again()
    {
        var alert = new EngineAlert();
        alert.Next(Failed);
        alert.Next(Running);
        Assert.NotNull(alert.Next(Failed));
    }

    [Fact]
    public void Missing_driver_is_announced_by_name() =>
        Assert.Contains("ViGEmBus", new EngineAlert().Next(new EngineStatus(EngineState.DriverMissing, MissingDriver: Driver.ViGEmBus)));

    [Fact]
    public void Hidden_controller_is_mentioned() =>
        Assert.Contains("tersembunyi", new EngineAlert().Next(Failed with { RestoreFailed = true }));
}
