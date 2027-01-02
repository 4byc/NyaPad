using System.Buffers.Binary;

namespace NyaPad.Core;

/// <summary>What the Windows driver for Xbox controllers answers when asked for the state.</summary>
public static class XusbReport
{
    public const int Size = 29;

    static readonly (int From, PadButtons To)[] Buttons =
    [
        (0x0001, PadButtons.Up), (0x0002, PadButtons.Down), (0x0004, PadButtons.Left), (0x0008, PadButtons.Right),
        (0x0010, PadButtons.Options), (0x0020, PadButtons.Share), (0x0040, PadButtons.L3), (0x0080, PadButtons.R3),
        (0x0100, PadButtons.L1), (0x0200, PadButtons.R1), (0x0400, PadButtons.PS),
        (0x1000, PadButtons.Cross), (0x2000, PadButtons.Circle), (0x4000, PadButtons.Square), (0x8000, PadButtons.Triangle),
    ];

    /// <summary>The state, or null when no controller is behind the receiver.</summary>
    public static PadState? Parse(ReadOnlySpan<byte> report)
    {
        if (report.Length < Size || report[2] == 0) return null;
        var pressed = BinaryPrimitives.ReadUInt16LittleEndian(report[11..]);
        var buttons = PadButtons.None;
        foreach (var (from, to) in Buttons)
            if ((pressed & from) != 0) buttons |= to;
        return new PadState(buttons, Axis(report, 15), Up(report, 17), Axis(report, 19), Up(report, 21), Trigger(report[13]), Trigger(report[14]));
    }

    static short Axis(ReadOnlySpan<byte> report, int at) => BinaryPrimitives.ReadInt16LittleEndian(report[at..]);
    static short Up(ReadOnlySpan<byte> report, int at) => (short)~Axis(report, at); // up is positive there and negative here
    static short Trigger(byte value) => (short)(value * 32767 / 255);

    /// <summary>The command that sets both motors.</summary>
    public static byte[] Rumble(byte large, byte small) => [0, 0, large, small, 2];
}
