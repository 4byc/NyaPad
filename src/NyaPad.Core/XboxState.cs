namespace NyaPad.Core;

/// <summary>Xbox 360 controller state, in XInput units: stick up is positive, triggers are 0 to 255.</summary>
public readonly record struct XboxState(
    ushort Buttons,
    short LeftX, short LeftY, short RightX, short RightY,
    byte LeftTrigger, byte RightTrigger);
