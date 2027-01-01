namespace NyaPad.Core;

public sealed class LatencyMeter
{
    double total;

    public double AverageMs => Count == 0 ? 0 : total / Count;
    public double MaxMs { get; private set; }
    public int Count { get; private set; }

    public void Add(double ms)
    {
        total += ms;
        MaxMs = Math.Max(MaxMs, ms);
        Count++;
    }

    public void Reset() => (total, MaxMs, Count) = (0, 0, 0);
}
