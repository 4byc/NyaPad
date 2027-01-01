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

/// <summary>Decides what a click or tap on the touchpad does. The place where it starts counts until it ends.</summary>
public sealed class TouchClick
{
    static readonly TimeSpan LongestTap = TimeSpan.FromMilliseconds(200);
    static readonly TimeSpan TapLength = TimeSpan.FromMilliseconds(50), BetweenTaps = TimeSpan.FromMilliseconds(20);
    static readonly TimeSpan DragWait = TimeSpan.FromMilliseconds(180); // a left tap stays down this long, so the finger can come back and drag
    const float StillX = 0.03f, StillY = 0.06f; // the touchpad is twice as wide as high

    TouchPoint last = new(false, 0, 0);
    TouchPoint? start;
    bool two; // the click started with two fingers

    TouchPoint landed; // where the newest finger came down
    TimeSpan landedAt;
    bool touching, still, twoTouched;
    bool tapped, tapTwo, tapAgain, dragging;

    /// <summary>When <see cref="Update"/> must be called again, also without new input.</summary>
    public TimeSpan? Due { get; private set; }

    /// <summary>What the touchpad does now, or null if it is a normal button.</summary>
    public TouchAction? Update(in PadState s, TouchpadSettings t, TimeSpan now = default)
    {
        var laptop = t.Layout == TouchLayout.Whole && t.Mouse;
        var pressed = (s.Buttons & PadButtons.Touchpad) != 0;
        Wait(now);
        if (s.Touch.Down) Finger(s, pressed, laptop, now);
        else if (touching) Lifted(t.Tap && (laptop || t.Layout != TouchLayout.Whole) && still && !pressed && now - landedAt <= LongestTap, laptop, now);
        touching = s.Touch.Down;

        if (s.Touch.Down) last = s.Touch;
        if (!pressed) start = null;
        else if (start == null) (start, two) = (last, s.Touch.Down && s.Second.Down);

        if (t.Layout == TouchLayout.Whole && !t.Mouse) return null;
        if (start == null && dragging) return TouchAction.MouseLeft;
        if ((start ?? (tapped ? last : null)) is not { } at) return TouchAction.Off;
        if (!laptop) return t[Zone(at, t.Layout)];
        return (start != null ? two : tapTwo) ? TouchAction.MouseRight : TouchAction.MouseLeft;
    }

    void Wait(TimeSpan now)
    {
        if (!(Due <= now)) return;
        (tapped, Due) = (tapAgain, tapAgain ? now + DragWait : null);
        tapAgain = false;
    }

    void Finger(in PadState s, bool pressed, bool laptop, TimeSpan now)
    {
        if (!touching)
        {
            (landedAt, still, twoTouched) = (now, true, false);
            if (tapped && !tapTwo && laptop) (dragging, tapped, Due) = (true, false, null);
        }
        if (!touching || s.Touch.Contact != landed.Contact) landed = s.Touch;
        still &= !pressed && Math.Abs(s.Touch.X - landed.X) < StillX && Math.Abs(s.Touch.Y - landed.Y) < StillY;
        twoTouched |= s.Second.Down;
        dragging &= laptop && !pressed && !s.Second.Down;
    }

    void Lifted(bool tap, bool laptop, TimeSpan now)
    {
        // The second of two taps: first let go of the one that could have become a drag
        if (tap && dragging) (tapAgain, tapTwo, Due) = (true, false, now + BetweenTaps);
        else if (tap) (tapped, tapTwo, Due) = (true, twoTouched, now + (laptop && !twoTouched ? DragWait : TapLength));
        dragging = false;
    }

    public static TouchZone Zone(TouchPoint at, TouchLayout layout) => (at.X >= 0.5f, layout == TouchLayout.Corners && at.Y >= 0.5f) switch
    {
        (false, false) => TouchZone.TopLeft,
        (true, false) => TouchZone.TopRight,
        (false, true) => TouchZone.BottomLeft,
        _ => TouchZone.BottomRight,
    };
}
