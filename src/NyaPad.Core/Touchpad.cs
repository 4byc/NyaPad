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
    TouchPoint last = new(false, 0, 0);
    TouchPoint? start;
    bool two; // the click started with two fingers

    /// <summary>What the touchpad does now, or null if it is a normal button.</summary>
    public TouchAction? Update(in PadState s, TouchpadSettings t)
    {
        if (s.Touch.Down) last = s.Touch;
        if ((s.Buttons & PadButtons.Touchpad) == 0) start = null;
        else if (start == null) (start, two) = (last, s.Touch.Down && s.Second.Down);

        if (t.Layout == TouchLayout.Whole) return !t.Mouse ? null : start == null ? TouchAction.Off : two ? TouchAction.MouseRight : TouchAction.MouseLeft;
        return start is { } at ? t[Zone(at, t.Layout)] : TouchAction.Off;
    }

    public static TouchZone Zone(TouchPoint at, TouchLayout layout) => (at.X >= 0.5f, layout == TouchLayout.Corners && at.Y >= 0.5f) switch
    {
        (false, false) => TouchZone.TopLeft,
        (true, false) => TouchZone.TopRight,
        (false, true) => TouchZone.BottomLeft,
        _ => TouchZone.BottomRight,
    };
}
