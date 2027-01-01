using NyaPad.Core;

namespace NyaPad.Tests;

public class StickDriftTests
{
    readonly StickDrift drift = new();
    TimeSpan now;

    void Hold(double percent, int ms = 600, double shake = 0)
    {
        for (var t = 0; t < ms; t += 30, now += TimeSpan.FromMilliseconds(30))
            drift.Add((short)(32767 * (percent + (t / 30 % 2 == 0 ? shake : -shake)) / 100), 0, now);
    }

    void Release(double rest)
    {
        Hold(100, 200);
        Hold(rest);
    }

    [Fact]
    public void Three_releases_finish_the_test_with_the_worst_rest()
    {
        Release(1);
        Release(4);
        Assert.False(drift.Done);
        Release(2);
        Assert.True(drift.Done);
        Assert.InRange(drift.Rest, 3.9, 4.1);
    }

    [Fact]
    public void Lying_still_without_moving_first_counts_nothing()
    {
        Hold(5, 5000);
        Assert.Equal(0, drift.Releases);
    }

    [Fact]
    public void One_long_rest_counts_once()
    {
        Release(1);
        Hold(1, 5000);
        Assert.Equal(1, drift.Releases);
    }

    [Fact]
    public void Passing_through_the_middle_is_not_a_release()
    {
        for (var i = 0; i < 10; i++)
        {
            Hold(100, 200);
            Hold(0, 120);
        }
        Assert.Equal(0, drift.Releases);
    }

    [Fact]
    public void Held_at_the_edge_is_not_a_release()
    {
        Hold(100, 3000);
        Hold(80, 3000);
        Assert.Equal(0, drift.Releases);
    }

    [Fact]
    public void Shaky_stick_counts_with_its_furthest_point()
    {
        for (var i = 0; i < 3; i++)
        {
            Hold(100, 200);
            Hold(6, 600, shake: 1);
        }
        Assert.True(drift.Done);
        Assert.InRange(drift.Rest, 6.9, 7.1);
    }

    [Theory]
    [InlineData(0.55, DriftLevel.None, null)]
    [InlineData(2.9, DriftLevel.None, null)]
    [InlineData(4.2, DriftLevel.Light, 6)]
    [InlineData(10, DriftLevel.Light, 11)]
    [InlineData(18.5, DriftLevel.Strong, 20)]
    [InlineData(45, DriftLevel.Strong, 40)] // the largest dead zone there is
    public void Level_and_dead_zone_follow_the_rest(double rest, DriftLevel level, int? deadZone)
    {
        for (var i = 0; i < 3; i++) Release(rest);
        Assert.Equal(level, drift.Level);
        Assert.Equal(deadZone, drift.DeadZone);
    }

    [Fact]
    public void Suggested_dead_zone_stops_the_drift()
    {
        for (var i = 0; i < 3; i++) Release(4.2);
        var x = (short)(32767 * 4.2 / 100);
        Assert.Equal((0, 0), ProfileMapper.Stick(x, 0, new() { DeadZone = drift.DeadZone!.Value }));
    }
}
