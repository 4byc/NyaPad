using NyaPad.Core;

namespace NyaPad.Tests;

public class BatteryAlertTests
{
    static readonly PadInfo Pad = new(1, "DualShock 4", "A", true);
    readonly BatteryAlert alert = new();
    int second;

    // What is said while the battery stays like this for a while
    string?[] Stay(int? battery, bool charging = false, PadInfo? pad = null, int seconds = 30) =>
        [.. Enumerable.Range(0, seconds).Select(_ => alert.Next(new EngineStatus(EngineState.Running, Pad: pad ?? Pad, Battery: battery) { Charging = charging }, TimeSpan.FromSeconds(second++))).Where(t => t != null)];

    [Fact]
    public void Low_battery_is_said_once_and_again_when_almost_empty()
    {
        Assert.Empty(Stay(25));
        Assert.Contains("15%", Assert.Single(Stay(15)));
        Assert.Empty(Stay(10));
        Assert.Contains("5%", Assert.Single(Stay(5)));
        Assert.Empty(Stay(0));
    }

    [Fact]
    public void Starting_almost_empty_is_said_once()
    {
        Assert.Single(Stay(5));
        Assert.Empty(Stay(5));
    }

    [Fact]
    public void Charging_is_quiet_and_starts_over()
    {
        Assert.Empty(Stay(5, charging: true));
        Assert.Single(Stay(15));
        Assert.Empty(Stay(15, charging: true));
        Assert.Single(Stay(15));
    }

    [Fact]
    public void A_short_wrong_reading_is_ignored()
    {
        Assert.Empty(Stay(0, seconds: 5));
        Assert.Empty(Stay(80));
        Assert.Empty(Stay(0, seconds: 5));
    }

    [Fact]
    public void Connecting_again_does_not_repeat_it()
    {
        Assert.Single(Stay(15));
        alert.Next(new EngineStatus(EngineState.Running), TimeSpan.FromSeconds(second++));
        Assert.Empty(Stay(15));
    }

    [Fact]
    public void Another_controller_has_its_own_warning()
    {
        Assert.Single(Stay(15));
        Assert.Single(Stay(15, pad: new PadInfo(2, "DualSense", "B", true)));
    }

    [Fact]
    public void Unknown_battery_is_quiet() => Assert.Empty(Stay(null));
}
