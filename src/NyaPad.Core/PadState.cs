namespace NyaPad.Core;

[Flags]
public enum PadButtons : uint
{
    None = 0,
    Cross = 1, Circle = 2, Square = 4, Triangle = 8,
    L1 = 16, R1 = 32, L3 = 64, R3 = 128,
    Share = 256, Options = 512, PS = 1024, Touchpad = 2048,
    Up = 4096, Down = 8192, Left = 16384, Right = 32768,
}

/// <summary>PlayStation controller state, in SDL units: stick up/left is negative, triggers are 0 to 32767.</summary>
public readonly record struct PadState(
    PadButtons Buttons,
    short LeftX, short LeftY, short RightX, short RightY,
    short LeftTrigger, short RightTrigger,
    TouchPoint Touch = default,
    TouchPoint Second = default);

/// <summary>A finger on the touchpad; Touch is the newest one, Second the other one. X and Y go from 0 (left, top) to 1; every new touch has its own contact number.</summary>
public readonly record struct TouchPoint(bool Down, float X, float Y, int Contact = 0);
