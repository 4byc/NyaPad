namespace NyaPad.Core;

/// <summary>DualShock 4 state as in its own reports: stick down is 255, the middle 128.</summary>
public readonly record struct Ds4State(ushort Buttons, byte Special, byte LeftX, byte LeftY, byte RightX, byte RightY, byte LeftTrigger, byte RightTrigger);

public static class Ds4Mapper
{
    const ushort NoDirection = 8, L2 = 0x0400, R2 = 0x0800;

    static readonly (PadButtons From, ushort To)[] Buttons =
    [
        (PadButtons.Square, 0x0010), (PadButtons.Cross, 0x0020), (PadButtons.Circle, 0x0040), (PadButtons.Triangle, 0x0080),
        (PadButtons.L1, 0x0100), (PadButtons.R1, 0x0200), (PadButtons.Share, 0x1000), (PadButtons.Options, 0x2000),
        (PadButtons.L3, 0x4000), (PadButtons.R3, 0x8000),
    ];

    public static Ds4State Map(in PadState s)
    {
        var (left, right) = (Trigger(s.LeftTrigger), Trigger(s.RightTrigger));
        var buttons = Direction(s.Buttons);
        foreach (var (from, to) in Buttons)
            if ((s.Buttons & from) != 0) buttons |= to;
        if (left > 0) buttons |= L2;
        if (right > 0) buttons |= R2;

        var special = (byte)(((s.Buttons & PadButtons.PS) != 0 ? 1 : 0) | ((s.Buttons & PadButtons.Touchpad) != 0 ? 2 : 0));
        return new Ds4State(buttons, special, Stick(s.LeftX), Stick(s.LeftY), Stick(s.RightX), Stick(s.RightY), left, right);
    }

    /// <summary>The motors a game asks for, or null if this message is about something else.</summary>
    public static (byte Large, byte Small)? Rumble(ReadOnlySpan<byte> report) =>
        report.Length >= 6 && report[0] == 0x05 && (report[1] & 1) != 0 ? (report[5], report[4]) : null;

    // Clockwise from 0 = up; opposite directions cancel out
    static ushort Direction(PadButtons b)
    {
        int Held(PadButtons button) => (b & button) != 0 ? 1 : 0;
        return (Held(PadButtons.Right) - Held(PadButtons.Left), Held(PadButtons.Down) - Held(PadButtons.Up)) switch
        {
            (0, -1) => 0,
            (1, -1) => 1,
            (1, 0) => 2,
            (1, 1) => 3,
            (0, 1) => 4,
            (-1, 1) => 5,
            (-1, 0) => 6,
            (-1, -1) => 7,
            _ => NoDirection,
        };
    }

    static byte Stick(short v) => (byte)((v + 32768) >> 8);

    static byte Trigger(short t) => (byte)(Math.Max(t, (short)0) * 255 / short.MaxValue);
}
