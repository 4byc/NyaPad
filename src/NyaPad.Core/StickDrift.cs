namespace NyaPad.Core;

public enum DriftLevel { None, Light, Strong }

/// <summary>Measures where a stick comes to rest after it was moved and let go. Drift often only shows then.</summary>
public sealed class StickDrift
{
    public const int Needed = 3;

    const double Moved = 60;      // percent from the center: the stick was really used
    const double RestLimit = 50;  // further out it is held, not let go
    const double Still = 4;       // percent it may shake while at rest
    static readonly TimeSpan RestTime = TimeSpan.FromMilliseconds(400);

    bool moved;
    (double X, double Y) anchor;
    TimeSpan since;
    double furthest;

    public int Releases { get; private set; }
    public bool Done => Releases >= Needed;

    /// <summary>The worst distance from the center at rest, in percent.</summary>
    public double Rest { get; private set; }

    // A healthy stick does not return to the exact center either
    public DriftLevel Level => Rest < 3 ? DriftLevel.None : Rest <= 10 ? DriftLevel.Light : DriftLevel.Strong;

    /// <summary>The dead zone that hides the drift, or null if none is needed.</summary>
    public int? DeadZone => Level == DriftLevel.None ? null : Math.Min((int)Math.Ceiling(Rest) + 1, StickSettings.MaxDeadZone);

    public void Add(short x, short y, TimeSpan now)
    {
        if (Done) return;
        var at = (X: x * 100.0 / short.MaxValue, Y: y * 100.0 / short.MaxValue);
        var distance = Length(at.X, at.Y);
        if (distance >= Moved) moved = true;
        if (!moved) return;

        if (distance > RestLimit || Length(at.X - anchor.X, at.Y - anchor.Y) > Still)
        {
            (anchor, since, furthest) = (at, now, distance);
            return;
        }
        furthest = Math.Max(furthest, distance);
        if (now - since < RestTime) return;
        moved = false;
        Releases++;
        Rest = Math.Max(Rest, furthest);
    }

    static double Length(double x, double y) => Math.Sqrt(x * x + y * y);
}
