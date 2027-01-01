using NyaPad.Core;

namespace NyaPad.Tests;

public class LatencyMeterTests
{
    readonly LatencyMeter meter = new();

    [Fact]
    public void Empty_meter_reads_zero() => Assert.Equal((0, 0, 0), (meter.AverageMs, meter.MaxMs, meter.Count));

    [Fact]
    public void Reports_average_and_maximum()
    {
        meter.Add(1);
        meter.Add(3);
        Assert.Equal((2, 3, 2), (meter.AverageMs, meter.MaxMs, meter.Count));
    }

    [Fact]
    public void Reset_starts_over()
    {
        meter.Add(5);
        meter.Reset();
        Assert.Equal((0, 0, 0), (meter.AverageMs, meter.MaxMs, meter.Count));
    }
}
