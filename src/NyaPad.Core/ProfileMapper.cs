namespace NyaPad.Core;

/// <summary>Turns what is pressed into what games should get, following the profile.</summary>
public static class ProfileMapper
{
    const short Full = short.MaxValue, Pressed = 16384; // a trigger counts as pressed half way

    // In the order of PadInput; the triggers are not buttons
    static readonly PadButtons[] Bits =
    [
        PadButtons.Cross, PadButtons.Circle, PadButtons.Square, PadButtons.Triangle, PadButtons.L1, PadButtons.R1, 0, 0, PadButtons.L3, PadButtons.R3,
        PadButtons.Share, PadButtons.Options, PadButtons.PS, PadButtons.Touchpad, PadButtons.Up, PadButtons.Down, PadButtons.Left, PadButtons.Right,
    ];

    /// <param name="touch">What the touchpad does instead of its own button, from <see cref="TouchClick"/>.</param>
    public static PadState Map(in PadState s, Profile p, TouchAction? touch = null)
    {
        if (touch is not { } action) return MapButtons(s, p);
        var mapped = MapButtons(s with { Buttons = s.Buttons & ~PadButtons.Touchpad }, p);
        return action switch
        {
            < TouchAction.Cross => mapped,
            TouchAction.L2 => mapped with { LeftTrigger = Full },
            TouchAction.R2 => mapped with { RightTrigger = Full },
            _ => mapped with { Buttons = mapped.Buttons | Bits[action - TouchAction.Cross] },
        };
    }

    static PadState MapButtons(in PadState s, Profile p)
    {
        var (leftX, leftY) = Stick(s.LeftX, s.LeftY, p.LeftStick);
        var (rightX, rightY) = Stick(s.RightX, s.RightY, p.RightStick);
        var moved = s with { LeftX = leftX, LeftY = leftY, RightX = rightX, RightY = rightY };
        return p.Buttons.Equals(ButtonMap.Default) ? moved : Remap(moved, p.Buttons);
    }

    public static byte Rumble(byte motor, Profile p) => (byte)(motor * p.Rumble / 100);

    public static (short X, short Y) Stick(short x, short y, StickSettings s)
    {
        if (s is { DeadZone: 0, Curve: StickCurve.Linear }) return (x, y);
        var distance = Math.Sqrt((double)x * x + (double)y * y) / Full;
        var dead = s.DeadZone / 100.0;
        if (distance <= dead) return (0, 0);
        // The corners of a stick's square are further out than 1 and stay as they are
        if (distance >= 1) return (x, y);
        var strength = Math.Pow((distance - dead) / (1 - dead), s.Curve switch { StickCurve.Smooth => 1.5, StickCurve.Fast => 0.7, _ => 1 });
        return (Scale(x, strength / distance), Scale(y, strength / distance));
    }

    static PadState Remap(in PadState s, ButtonMap map)
    {
        var buttons = PadButtons.None;
        short left = 0, right = 0;
        foreach (var from in ButtonMap.Inputs)
        {
            var value = from switch
            {
                PadInput.L2 => s.LeftTrigger,
                PadInput.R2 => s.RightTrigger,
                _ => (s.Buttons & Bits[(int)from]) != 0 ? Full : (short)0,
            };
            if (value <= 0) continue;
            switch (map[from])
            {
                case null: break;
                case PadInput.L2: left = Math.Max(left, value); break;
                case PadInput.R2: right = Math.Max(right, value); break;
                case { } to when value >= Pressed: buttons |= Bits[(int)to]; break;
            }
        }
        return s with { Buttons = buttons, LeftTrigger = left, RightTrigger = right };
    }

    static short Scale(short value, double factor) => (short)Math.Clamp(Math.Round(value * factor), short.MinValue, short.MaxValue);
}
