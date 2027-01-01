namespace NyaPad.Core;

public static class XboxMapper
{
    // XInput button bits
    static readonly (PadButtons From, ushort To)[] ButtonMap =
    [
        (PadButtons.Up, 0x0001), (PadButtons.Down, 0x0002), (PadButtons.Left, 0x0004), (PadButtons.Right, 0x0008),
        (PadButtons.Options, 0x0010), (PadButtons.Share, 0x0020), (PadButtons.L3, 0x0040), (PadButtons.R3, 0x0080),
        (PadButtons.L1, 0x0100), (PadButtons.R1, 0x0200), (PadButtons.PS, 0x0400),
        (PadButtons.Cross, 0x1000), (PadButtons.Circle, 0x2000), (PadButtons.Square, 0x4000), (PadButtons.Triangle, 0x8000),
    ];

    public static XboxState Map(in PadState s)
    {
        ushort buttons = 0;
        foreach (var (from, to) in ButtonMap)
            if ((s.Buttons & from) != 0) buttons |= to;

        return new XboxState(buttons,
            s.LeftX, FlipY(s.LeftY), s.RightX, FlipY(s.RightY),
            Trigger(s.LeftTrigger), Trigger(s.RightTrigger));
    }

    // -(-32768) does not fit in a short
    static short FlipY(short y) => (short)Math.Min(-y, short.MaxValue);

    static byte Trigger(short t) => (byte)(Math.Max(t, (short)0) * 255 / short.MaxValue);
}
