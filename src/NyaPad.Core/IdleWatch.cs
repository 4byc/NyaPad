namespace NyaPad.Core;

/// <summary>Knows how long a controller has not been used.</summary>
public sealed class IdleWatch(TimeSpan start)
{
    // A resting stick trembles and may sit off the middle; neither is use
    const int Moved = 3000, StickHeld = 8000, TriggerHeld = 3000;

    TimeSpan used = start;
    PadState last;
    bool held;

    public void See(in PadState s, TimeSpan now)
    {
        var holds = s.Buttons != 0 || s.Touch.Down || s.Second.Down
            || s.LeftTrigger > TriggerHeld || s.RightTrigger > TriggerHeld
            || Far(s.LeftX, 0, StickHeld) || Far(s.LeftY, 0, StickHeld) || Far(s.RightX, 0, StickHeld) || Far(s.RightY, 0, StickHeld);
        var moved = Far(s.LeftX, last.LeftX, Moved) || Far(s.LeftY, last.LeftY, Moved) || Far(s.RightX, last.RightX, Moved) || Far(s.RightY, last.RightY, Moved);
        if (holds || held || moved) (used, last, Used) = (now, s, true);
        held = holds;
    }

    /// <summary>Whether anything was ever pressed or moved.</summary>
    public bool Used { get; private set; }

    /// <summary>Starts counting again.</summary>
    public void Use(TimeSpan now) => used = now;

    public bool IsIdle(TimeSpan now, TimeSpan limit) => Left(now, limit) == TimeSpan.Zero;

    /// <summary>The time until the controller counts as idle. Something held keeps it at the limit.</summary>
    public TimeSpan Left(TimeSpan now, TimeSpan limit)
    {
        if (held) return limit;
        var left = limit - (now - used);
        return left > TimeSpan.Zero ? left : TimeSpan.Zero;
    }

    static bool Far(int a, int b, int distance) => Math.Abs(a - b) > distance;
}
