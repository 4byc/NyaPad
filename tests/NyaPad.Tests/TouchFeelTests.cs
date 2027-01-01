using NyaPad.Core;

namespace NyaPad.Tests;

/// <summary>The touchpad as a laptop touchpad: pointer speed, steadiness, and scrolling that runs out.</summary>
public class TouchFeelTests
{
    static readonly TouchpadSettings Laptop = new() { Mouse = true };
    readonly FakeMouse mouse = new();
    readonly MouseControl control;
    double ms = 1000;
    int contact;

    public TouchFeelTests() => control = new MouseControl(mouse);

    TimeSpan Now => TimeSpan.FromMilliseconds(ms);

    void Land() => contact += 2;
    void Lift() => control.Touch(default, Laptop, now: Now);

    // A report every 4 ms, like the controller sends
    void Slide(double length, double over, double fromX = 0.3, bool two = false, bool pressed = false, bool down = false)
    {
        var steps = (int)(over / 4);
        for (var i = 0; i <= steps; i++, ms += 4)
        {
            var at = (float)(length * i / steps);
            var finger = down ? new TouchPoint(true, 0.5f, 0.1f + at, contact) : new TouchPoint(true, (float)fromX + at, 0.5f, contact);
            control.Touch(finger, Laptop, two ? new(true, 0.1f, 0.5f, contact - 1) : default, Now, pressed);
            control.Tick(Now);
        }
    }

    void Wait(double time)
    {
        for (var end = ms + time; ms < end; ms += 2) control.Tick(Now);
    }

    [Fact]
    public void Fast_finger_goes_further_than_a_slow_one_over_the_same_way()
    {
        Land();
        Slide(0.3, 1500);
        Lift();
        var slow = mouse.X;
        Land();
        Slide(0.3, 60);
        Assert.InRange(slow, 60, 250);
        Assert.InRange(mouse.X - slow, slow * 2.5, slow * 6);
    }

    [Fact]
    public void Wobble_of_a_tap_does_not_move_the_mouse()
    {
        Land();
        Slide(0.006, 80);
        Lift();
        Assert.Equal((0, 0), (mouse.X, mouse.Y));
    }

    [Fact]
    public void Pressing_down_does_not_move_the_mouse_but_dragging_does()
    {
        Land();
        Slide(0.2, 200);
        var before = mouse.X;
        Slide(0.015, 80, fromX: 0.5, pressed: true);
        Assert.Equal(before, mouse.X);
        Slide(0.2, 200, fromX: 0.515, pressed: true);
        Assert.True(mouse.X > before + 50);
    }

    [Fact]
    public void Either_finger_scrolls()
    {
        Land();
        for (var i = 0; i <= 50; i++, ms += 4) control.Touch(new(true, 0.9f, 0.9f, contact), Laptop, new(true, 0.1f, 0.1f + i * 0.01f, contact - 1), Now);
        Assert.InRange(mouse.Wheel, 200, 1500);
    }

    [Fact]
    public void Scroll_runs_out_slowly_after_a_flick()
    {
        Land();
        Slide(0.5, 100, two: true, down: true);
        Lift();
        var lifted = mouse.Wheel;
        Wait(200);
        var early = mouse.Wheel - lifted;
        Wait(200);
        var later = mouse.Wheel - lifted - early;
        Assert.True(early > later && later > 0, $"{early} then {later}");
        Wait(5000);
        var end = mouse.Wheel;
        Wait(1000);
        Assert.Equal(end, mouse.Wheel);
    }

    [Fact]
    public void Flick_also_runs_out_when_the_fingers_lift_one_by_one()
    {
        Land();
        Slide(0.5, 100, two: true, down: true);
        control.Touch(new(true, 0.1f, 0.5f, contact - 1), Laptop, now: Now);
        ms += 12;
        Lift();
        var lifted = mouse.Wheel;
        Wait(200);
        Assert.True(mouse.Wheel > lifted);
        Assert.Equal((0, 0), (mouse.X, mouse.Y));
    }

    [Fact]
    public void New_touch_stops_the_scroll()
    {
        Land();
        Slide(0.5, 100, two: true, down: true);
        Lift();
        Wait(50);
        Land();
        Slide(0, 8);
        var stopped = mouse.Wheel;
        Wait(300);
        Assert.Equal(stopped, mouse.Wheel);
    }

    [Fact]
    public void Resting_before_the_lift_stops_the_scroll()
    {
        Land();
        Slide(0.5, 100, two: true, down: true);
        ms += 150;
        Lift();
        var stopped = mouse.Wheel;
        Wait(300);
        Assert.Equal(stopped, mouse.Wheel);
    }

    [Fact]
    public void Reset_stops_the_scroll()
    {
        Land();
        Slide(0.5, 100, two: true, down: true);
        Lift();
        control.Reset();
        var stopped = mouse.Wheel;
        Wait(300);
        Assert.Equal(stopped, mouse.Wheel);
    }

    [Fact]
    public void Finger_left_after_scrolling_does_not_nudge_the_mouse()
    {
        Land();
        Slide(0.5, 400, two: true, down: true);
        for (var i = 0; i <= 20; i++, ms += 4) control.Touch(new(true, 0.1f + i * 0.002f, 0.5f, contact - 1), Laptop, now: Now);
        Assert.Equal((0, 0), (mouse.X, mouse.Y));
    }
}
