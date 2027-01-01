namespace NyaPad.Core;

[Flags]
public enum MouseButtons { None = 0, Left = 1, Right = 2, Middle = 4 }

public interface IMouse
{
    void Move(int x, int y);
    void Button(MouseButtons button, bool down);

    /// <summary>120 is one step of a mouse wheel; positive is up.</summary>
    void Scroll(int amount);
}

public enum GyroMode { Off, WhileL2, Always }

public sealed record GyroSettings
{
    public GyroMode Mode { get; init; }
    public int Speed { get; init; } = 50; // 1 to 100
}

/// <summary>Turning speed in radians per second: yaw is positive to the left, pitch is positive up.</summary>
public readonly record struct MotionSample(float Yaw, float Pitch, TimeSpan Elapsed);

/// <summary>Turns finger and controller movement into mouse movement and holds mouse buttons.</summary>
public sealed class MouseControl(IMouse mouse)
{
    const double PixelsPerWidth = 20, PixelsPerHeight = 10; // per step of speed; the touchpad is twice as wide as high
    const double WheelPerHeight = 24;                       // per step of speed; 120 is one step of a mouse wheel
    const int WheelStep = 30;                               // sent in quarters of a wheel step
    const double PixelsPerRadian = 24;                      // per step of speed
    const float AtRest = 0.02f;                             // radians per second; the sensor is never fully still
    const short Aiming = 8192;                              // L2 a quarter down
    static readonly TimeSpan LongestStep = TimeSpan.FromMilliseconds(100);
    static readonly MouseButtons[] All = [MouseButtons.Left, MouseButtons.Right, MouseButtons.Middle];

    TouchPoint last;
    double restWheel;
    double restX, restY; // parts of a pixel, kept so slow movement is not lost
    MouseButtons held;

    /// <param name="two">Two fingers are down: they scroll instead.</param>
    public void Touch(TouchPoint finger, TouchpadSettings s, bool two = false)
    {
        if (s.Mouse && finger.Down && last.Down && finger.Contact == last.Contact)
        {
            if (two) Scroll((finger.Y - last.Y) * WheelPerHeight * s.Speed);
            else Move((finger.X - last.X) * PixelsPerWidth * s.Speed, (finger.Y - last.Y) * PixelsPerHeight * s.Speed);
        }
        if (!two) restWheel = 0;
        last = finger;
    }

    public void Gyro(MotionSample m, GyroSettings s, short leftTrigger)
    {
        if (s.Mode == GyroMode.Off || (s.Mode == GyroMode.WhileL2 && leftTrigger < Aiming)) return;
        if (Math.Abs(m.Yaw) < AtRest && Math.Abs(m.Pitch) < AtRest) return;
        var scale = (m.Elapsed < LongestStep ? m.Elapsed : LongestStep).TotalSeconds * PixelsPerRadian * s.Speed;
        Move(-m.Yaw * scale, -m.Pitch * scale);
    }

    public void Hold(MouseButtons buttons)
    {
        foreach (var b in All)
            if (((held ^ buttons) & b & held) != 0) mouse.Button(b, down: false);
        foreach (var b in All)
            if (((held ^ buttons) & b & buttons) != 0) mouse.Button(b, down: true);
        held = buttons;
    }

    void Scroll(double amount)
    {
        restWheel += amount;
        var whole = (int)Math.Round(restWheel, 3) / WheelStep * WheelStep;
        if (whole == 0) return;
        restWheel -= whole;
        mouse.Scroll(whole);
    }

    void Move(double x, double y)
    {
        (restX, restY) = (restX + x, restY + y);
        var (wholeX, wholeY) = ((int)restX, (int)restY);
        if ((wholeX | wholeY) == 0) return;
        (restX, restY) = (restX - wholeX, restY - wholeY);
        mouse.Move(wholeX, wholeY);
    }
}
