using NyaPad.Core;

namespace NyaPad.Linux.Devices;

/// <summary>Turns a state into the changes an Xbox 360 controller would report on Linux.</summary>
sealed class XboxEvents
{
    // Linux's Xbox driver has X and Y at the codes of the upper and left button, the other way around than PlayStation controllers
    public static readonly (ushort Code, PadButtons Button)[] Keys =
    [
        (Code.BTN_SOUTH, PadButtons.Cross), (Code.BTN_EAST, PadButtons.Circle), (Code.BTN_NORTH, PadButtons.Square), (Code.BTN_WEST, PadButtons.Triangle),
        (Code.BTN_TL, PadButtons.L1), (Code.BTN_TR, PadButtons.R1), (Code.BTN_THUMBL, PadButtons.L3), (Code.BTN_THUMBR, PadButtons.R3),
        (Code.BTN_SELECT, PadButtons.Share), (Code.BTN_START, PadButtons.Options), (Code.BTN_MODE, PadButtons.PS),
    ];

    readonly Dictionary<(ushort, ushort), int> sent = [];

    /// <summary>What changed since the last call, with the end of the report; nothing when nothing changed.</summary>
    public List<(ushort Type, ushort Code, int Value)> Next(in PadState s)
    {
        List<(ushort, ushort, int)> changes = [];
        void Add(ushort type, ushort code, int value)
        {
            if (sent.GetValueOrDefault((type, code)) == value) return;
            sent[(type, code)] = value;
            changes.Add((type, code, value));
        }
        foreach (var (code, button) in Keys) Add(Code.EV_KEY, code, (s.Buttons & button) != 0 ? 1 : 0);
        Add(Code.EV_ABS, Code.ABS_X, s.LeftX);
        Add(Code.EV_ABS, Code.ABS_Y, s.LeftY);
        Add(Code.EV_ABS, Code.ABS_RX, s.RightX);
        Add(Code.EV_ABS, Code.ABS_RY, s.RightY);
        Add(Code.EV_ABS, Code.ABS_Z, Trigger(s.LeftTrigger));
        Add(Code.EV_ABS, Code.ABS_RZ, Trigger(s.RightTrigger));
        Add(Code.EV_ABS, Code.ABS_HAT0X, Side(s.Buttons, PadButtons.Left, PadButtons.Right));
        Add(Code.EV_ABS, Code.ABS_HAT0Y, Side(s.Buttons, PadButtons.Up, PadButtons.Down));
        if (changes.Count > 0) changes.Add((Code.EV_SYN, 0, 0));
        return changes;
    }

    static int Trigger(short t) => Math.Max(t, (short)0) * 255 / short.MaxValue;
    static int Side(PadButtons now, PadButtons less, PadButtons more) => ((now & more) != 0 ? 1 : 0) - ((now & less) != 0 ? 1 : 0);
}
