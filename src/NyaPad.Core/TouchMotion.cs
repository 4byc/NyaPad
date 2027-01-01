namespace NyaPad.Core;

/// <summary>
/// Makes the touchpad move the mouse like a laptop's. A slow finger is precise and a fast one goes far, a tap or press
/// doesn't nudge the mouse, and two fingers scroll (running out after a flick) or go back and forward.
/// </summary>
public sealed class TouchMotion(IMouse mouse, Action<double, double> move)
{
    const double Width = 52, Height = 26;         // millimetres of the touchpad; all lengths below are in them
    const double PixelsPerMm = 10.0 / 26;         // per step of the speed setting, at a normal finger speed
    const double WheelPerMm = 24.0 / 26;          // same; 120 is one step of a mouse wheel
    const int WheelStep = 15;                     // small steps look smooth; 120 would jump
    const double LandedHold = 0.5, PressedHold = 1.2, LeftOverHold = 3; // how far a finger must go before the mouse follows
    const double Decided = 1, SwipeLength = 7.8;
    const double SlowGain = 0.45, MoreGain = 2.2, FastSpeed = 180;      // gain = Slow + More * v² / (v² + Fast²)
    const double SlowestGlide = 60, SmallestFlick = 300;                // wheel units per second
    static readonly TimeSpan Smoothing = TimeSpan.FromMilliseconds(20), GlideFall = TimeSpan.FromMilliseconds(350);
    static readonly TimeSpan Resting = TimeSpan.FromMilliseconds(60), LastFinger = TimeSpan.FromMilliseconds(100);

    TouchPoint last, lastSecond;
    bool wasPressed;
    TimeSpan lastAt, movedAt;
    double speed;                                 // of the finger, mm per second, smoothed
    double hold, heldX, heldY;

    bool? scrolling;                              // what two fingers do until one lifts; null while they have hardly moved
    bool swiped;
    double sideways, along, restWheel;
    double flow;                                  // wheel units per second, smoothed
    bool gliding;
    TimeSpan glidingSince, glidedAt;

    public void Touch(TouchPoint finger, TouchPoint second, bool pressed, TouchpadSettings s, TimeSpan now)
    {
        var (two, hadTwo) = (second.Down, lastSecond.Down);
        var landed = finger.Down && !Known(finger);
        var (x, y) = Farther(Moved(finger), Moved(second));
        var elapsed = now - lastAt;
        if (x != 0 || y != 0) movedAt = now;

        if (landed || (pressed && !wasPressed)) gliding = false;
        if (landed) (speed, hold, heldX, heldY) = (0, LandedHold, 0, 0);
        if (pressed != wasPressed) (hold, heldX, heldY) = (PressedHold, 0, 0);
        if (two && !hadTwo) (scrolling, swiped, sideways, along, restWheel, flow) = (null, false, 0, 0, 0, 0);
        if (!two && hadTwo)
        {
            if (s.Mouse && scrolling == true && now - movedAt <= Resting && Math.Abs(flow) >= SmallestFlick)
                (gliding, glidingSince, glidedAt) = (true, now, now);
            (speed, hold, heldX, heldY) = (0, LeftOverHold, 0, 0);
        }

        if (s.Mouse && finger.Down)
        {
            speed = Smooth(speed, Math.Sqrt(x * x + y * y), elapsed);
            var gain = elapsed <= TimeSpan.Zero ? 1 : SlowGain + MoreGain * speed * speed / (speed * speed + FastSpeed * FastSpeed);
            if (two) Two(x, y, gain * WheelPerMm * s.Speed, elapsed);
            else if (!Held(x, y)) move(x * gain * PixelsPerMm * s.Speed, y * gain * PixelsPerMm * s.Speed);
        }
        (last, lastSecond, wasPressed, lastAt) = (finger, second, pressed, now);
    }

    /// <summary>Lets a scroll run out. Called all the time.</summary>
    public void Tick(TimeSpan now)
    {
        if (!gliding) return;
        var elapsed = now - glidedAt;
        glidedAt = now;
        Scroll(flow * elapsed.TotalSeconds);
        flow *= Math.Exp(-elapsed / GlideFall);
        // A finger that stays down wants the page to stay too
        if (Math.Abs(flow) < SlowestGlide || (last.Down && now - glidingSince > LastFinger)) gliding = false;
    }

    /// <summary>Forgets the fingers and stops a running scroll.</summary>
    public void Reset() => (last, lastSecond, wasPressed, gliding) = (default, default, false, false);

    bool Known(TouchPoint p) => Before(p).Down;

    TouchPoint Before(TouchPoint p) =>
        last.Down && last.Contact == p.Contact ? last : lastSecond.Down && lastSecond.Contact == p.Contact ? lastSecond : default;

    (double X, double Y) Moved(TouchPoint p) =>
        p.Down && Before(p) is { Down: true } from ? ((p.X - from.X) * Width, (p.Y - from.Y) * Height) : (0, 0);

    // One thumb often rests while the other one scrolls
    static (double X, double Y) Farther((double X, double Y) a, (double X, double Y) b) =>
        a.X * a.X + a.Y * a.Y >= b.X * b.X + b.Y * b.Y ? a : b;

    static double Smooth(double old, double way, TimeSpan elapsed) =>
        elapsed <= TimeSpan.Zero ? old : old + (way / elapsed.TotalSeconds - old) * (1 - Math.Exp(-elapsed / Smoothing));

    bool Held(double x, double y)
    {
        if (hold == 0) return false;
        (heldX, heldY) = (heldX + x, heldY + y);
        if (heldX * heldX + heldY * heldY < hold * hold) return true;
        hold = 0;
        return false;
    }

    void Two(double x, double y, double wheel, TimeSpan elapsed)
    {
        (sideways, along) = (sideways + x, along + y);
        if (scrolling == null)
        {
            if (Math.Max(Math.Abs(sideways), Math.Abs(along)) < Decided) return;
            scrolling = Math.Abs(along) >= Math.Abs(sideways);
            y = along;
        }
        if (scrolling == true)
        {
            flow = Smooth(flow, y * wheel, elapsed);
            Scroll(y * wheel);
        }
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
}
