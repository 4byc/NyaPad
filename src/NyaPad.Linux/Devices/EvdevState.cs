using NyaPad.Core;

namespace NyaPad.Linux.Devices;

/// <summary>Puts together what is pressed from the single changes that Linux reports for a PlayStation controller.</summary>
sealed class EvdevState
{
    public static readonly ushort[] Axes = [Code.ABS_X, Code.ABS_Y, Code.ABS_RX, Code.ABS_RY, Code.ABS_Z, Code.ABS_RZ, Code.ABS_HAT0X, Code.ABS_HAT0Y];

    public static readonly (ushort Code, PadButtons Button)[] Keys =
    [
        (Code.BTN_SOUTH, PadButtons.Cross), (Code.BTN_EAST, PadButtons.Circle), (Code.BTN_WEST, PadButtons.Square), (Code.BTN_NORTH, PadButtons.Triangle),
        (Code.BTN_TL, PadButtons.L1), (Code.BTN_TR, PadButtons.R1), (Code.BTN_THUMBL, PadButtons.L3), (Code.BTN_THUMBR, PadButtons.R3),
        (Code.BTN_SELECT, PadButtons.Share), (Code.BTN_START, PadButtons.Options), (Code.BTN_MODE, PadButtons.PS),
    ];

    readonly Dictionary<ushort, (int Min, int Max)> ranges = [];

    public PadState State { get; private set; }

    public void SetRange(ushort axis, int min, int max) => ranges[axis] = (min, max);

    public void Apply(ushort type, ushort code, int value)
    {
        if (type == Code.EV_KEY)
        {
            foreach (var (key, button) in Keys)
                if (key == code) Set(button, value != 0);
            return;
        }
        if (type != Code.EV_ABS) return;
        State = code switch
        {
            Code.ABS_X => State with { LeftX = Stick(code, value) },
            Code.ABS_Y => State with { LeftY = Stick(code, value) },
            Code.ABS_RX => State with { RightX = Stick(code, value) },
            Code.ABS_RY => State with { RightY = Stick(code, value) },
            Code.ABS_Z => State with { LeftTrigger = Trigger(code, value) },
            Code.ABS_RZ => State with { RightTrigger = Trigger(code, value) },
            _ => State,
        };
        if (code == Code.ABS_HAT0X) { Set(PadButtons.Left, value < 0); Set(PadButtons.Right, value > 0); }
        if (code == Code.ABS_HAT0Y) { Set(PadButtons.Up, value < 0); Set(PadButtons.Down, value > 0); }
    }

    void Set(PadButtons button, bool down) => State = State with { Buttons = down ? State.Buttons | button : State.Buttons & ~button };

    double Part(ushort axis, int value)
    {
        var (min, max) = ranges.GetValueOrDefault(axis, (0, 255));
        return max <= min ? double.NaN : Math.Clamp((value - min) / (double)(max - min), 0, 1);
    }

    short Stick(ushort axis, int value) => Part(axis, value) is var p && double.IsNaN(p) ? (short)0 : (short)Math.Round(p * 65535 - 32768);
    short Trigger(ushort axis, int value) => Part(axis, value) is var p && double.IsNaN(p) ? (short)0 : (short)Math.Round(p * short.MaxValue);
}
