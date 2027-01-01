namespace NyaPad.Core;

public enum TouchLayout { Whole, LeftRight, Corners }

public enum TouchZone { TopLeft, TopRight, BottomLeft, BottomRight }

/// <summary>What a touchpad zone does. From Cross on, the same order as <see cref="PadInput"/>.</summary>
public enum TouchAction
{
    Off, MouseLeft, MouseRight, MouseMiddle,
    Cross, Circle, Square, Triangle, L1, R1, L2, R2, L3, R3, Share, Options, PS, Touchpad, Up, Down, Left, Right,
}

public sealed record TouchpadSettings
{
    public TouchLayout Layout { get; init; }

    // With LeftRight, the top ones are the whole left and right side
    public TouchAction TopLeft { get; init; } = TouchAction.MouseLeft;
    public TouchAction TopRight { get; init; } = TouchAction.MouseRight;
    public TouchAction BottomLeft { get; init; } = TouchAction.Share;
    public TouchAction BottomRight { get; init; } = TouchAction.Options;

    /// <summary>A short, still touch counts as a click too.</summary>
    public bool Tap { get; init; } = true;

    /// <summary>Sliding a finger moves the mouse, two fingers scroll.</summary>
    public bool Mouse { get; init; }
    public int Speed { get; init; } = 50; // 1 to 100

    public TouchAction this[TouchZone zone] => zone switch
    {
        TouchZone.TopLeft => TopLeft,
        TouchZone.TopRight => TopRight,
        TouchZone.BottomLeft => BottomLeft,
        _ => BottomRight,
    };
}

/// <summary>Decides what a click on the touchpad does. The place where the click starts counts until it ends.</summary>
public sealed class TouchClick
{
    static readonly TimeSpan LongestTap = TimeSpan.FromMilliseconds(200), TapLength = TimeSpan.FromMilliseconds(50);
    const float StillX = 0.03f, StillY = 0.06f; // the touchpad is twice as wide as high

    TouchPoint last = new(false, 0, 0);
    TouchPoint? start;
    bool two; // the click started with two fingers

    TouchPoint landed; // where the newest finger came down
    TimeSpan landedAt;
    bool touching, still, twoTouched, tapTwo;

    /// <summary>When a tap lets go again; <see cref="Update"/> must be called then.</summary>
    public TimeSpan? TapEnds { get; private set; }

    /// <summary>What the touchpad does now, or null if it is a normal button.</summary>
    public TouchAction? Update(in PadState s, TouchpadSettings t, TimeSpan now = default)
    {
        var pressed = (s.Buttons & PadButtons.Touchpad) != 0;
        Tap(s, pressed, t, now);
        if (s.Touch.Down) last = s.Touch;
        if (!pressed) start = null;
        else if (start == null) (start, two) = (last, s.Touch.Down && s.Second.Down);

        if (t.Layout == TouchLayout.Whole && !t.Mouse) return null;
        var at = start ?? (TapEnds != null ? last : null);
        if (at == null) return TouchAction.Off;
        if (t.Layout != TouchLayout.Whole) return t[Zone(at.Value, t.Layout)];
        return (start != null ? two : tapTwo) ? TouchAction.MouseRight : TouchAction.MouseLeft;
    }

    void Tap(in PadState s, bool pressed, TouchpadSettings t, TimeSpan now)
    {
        if (TapEnds <= now) TapEnds = null;
        var finger = s.Touch;
        if (finger.Down)
        {
            if (!touching) (landedAt, still, twoTouched) = (now, true, false);
            if (!touching || finger.Contact != landed.Contact) landed = finger;
            still &= !pressed && Math.Abs(finger.X - landed.X) < StillX && Math.Abs(finger.Y - landed.Y) < StillY;
            twoTouched |= s.Second.Down;
        }
        else if (touching && still && !pressed && now - landedAt <= LongestTap && t.Tap && (t.Mouse || t.Layout != TouchLayout.Whole))
            (TapEnds, tapTwo) = (now + TapLength, twoTouched);
        touching = finger.Down;
    }

    public static TouchZone Zone(TouchPoint at, TouchLayout layout) => (at.X >= 0.5f, layout == TouchLayout.Corners && at.Y >= 0.5f) switch
    {
        (false, false) => TouchZone.TopLeft,
        (true, false) => TouchZone.TopRight,
        (false, true) => TouchZone.BottomLeft,
        _ => TouchZone.BottomRight,
    };
}
