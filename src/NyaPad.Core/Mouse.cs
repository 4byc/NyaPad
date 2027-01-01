namespace NyaPad.Core;

[Flags]
public enum MouseButtons { None = 0, Left = 1, Right = 2, Middle = 4, Back = 8, Forward = 16 }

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
    const double Decided = 0.04, SwipeLength = 0.15;        // parts of the height and of the width
    const double PixelsPerRadian = 24;                      // per step of speed
    const float AtRest = 0.02f;                             // radians per second; the sensor is never fully still
    const short Aiming = 8192;                              // L2 a quarter down
    static readonly TimeSpan LongestStep = TimeSpan.FromMilliseconds(100);
    static readonly MouseButtons[] All = [MouseButtons.Left, MouseButtons.Right, MouseButtons.Middle];

    TouchPoint last;
    double restWheel;
    double sideways, along; // how far two fingers went, in parts of the touchpad
    bool? scrolling;        // what they do until they lift; null while they have hardly moved
    bool swiped;
    double restX, restY; // parts of a pixel, kept so slow movement is not lost
    MouseButtons held;

    /// <param name="two">Two fingers are down: they scroll, or go back and forward.</param>
    public void Touch(TouchPoint finger, TouchpadSettings s, bool two = false)
    {
        if (s.Mouse && finger.Down && last.Down && finger.Contact == last.Contact)
        {
            if (two) Two(finger.X - last.X, finger.Y - last.Y, s.Speed);
            else Move((finger.X - last.X) * PixelsPerWidth * s.Speed, (finger.Y - last.Y) * PixelsPerHeight * s.Speed);
        }
        if (!two) (restWheel, sideways, along, scrolling, swiped) = (0, 0, 0, null, false);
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

    void Two(double x, double y, int speed)
    {
        (sideways, along) = (sideways + x, along + y);
        if (scrolling == null)
        {
            var (width, height) = (Math.Abs(sideways) * 2, Math.Abs(along));
            if (Math.Max(width, height) < Decided) return;
            scrolling = height >= width;
            y = along;
        }
        if (scrolling == true) Scroll(y * WheelPerHeight * speed);
        else if (!swiped && Math.Abs(sideways) >= SwipeLength)
        {
            swiped = true;
            var button = sideways > 0 ? MouseButtons.Back : MouseButtons.Forward;
            mouse.Button(button, down: true);
            mouse.Button(button, down: false);
        }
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
