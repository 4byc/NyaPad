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
public sealed class MouseControl
{
    const double PixelsPerRadian = 24;                      // per step of speed
    const float AtRest = 0.02f;                             // radians per second; the sensor is never fully still
    const short Aiming = 8192;                              // L2 a quarter down
    static readonly TimeSpan LongestStep = TimeSpan.FromMilliseconds(100);
    static readonly MouseButtons[] All = [MouseButtons.Left, MouseButtons.Right, MouseButtons.Middle];

    readonly IMouse mouse;
    readonly TouchMotion touch;
    double restX, restY; // parts of a pixel, kept so slow movement is not lost
    MouseButtons held;

    public MouseControl(IMouse mouse) => (this.mouse, touch) = (mouse, new TouchMotion(mouse, Move));

    public void Touch(TouchPoint finger, TouchpadSettings s, TouchPoint second = default, TimeSpan now = default, bool pressed = false) =>
        touch.Touch(finger, second, pressed, s, now);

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

    /// <summary>Lets a scroll run out. Called all the time.</summary>
    public void Tick(TimeSpan now) => touch.Tick(now);

    /// <summary>Forgets the fingers and stops a running scroll.</summary>
    public void Reset() => touch.Reset();

    void Move(double x, double y)
    {
        (restX, restY) = (restX + x, restY + y);
        var (wholeX, wholeY) = ((int)restX, (int)restY);
        if ((wholeX | wholeY) == 0) return;
        (restX, restY) = (restX - wholeX, restY - wholeY);
        mouse.Move(wholeX, wholeY);
    }
}
