using NyaPad.Core;

namespace NyaPad.Tests;

public class TouchpadTests
{
    readonly TouchClick click = new();
    static PadState At(float x, float y, bool pressed = true, bool finger = true) =>
        new() { Buttons = pressed ? PadButtons.Touchpad : 0, Touch = new(finger, x, y) };

    [Fact]
    public void Whole_touchpad_stays_a_normal_button() => Assert.Null(click.Update(At(0.1f, 0.1f), new()));

    [Fact]
    public void Whole_touchpad_used_as_a_mouse_clicks_left() =>
        Assert.Equal(TouchAction.MouseLeft, click.Update(At(0.9f, 0.9f), new() { Mouse = true }));

    [Fact]
    public void Click_with_two_fingers_is_a_right_click_until_it_ends()
    {
        var mouse = new TouchpadSettings { Mouse = true };
        var two = At(0.5f, 0.5f) with { Second = new(true, 0.2f, 0.5f) };
        Assert.Equal(TouchAction.MouseRight, click.Update(two, mouse));
        Assert.Equal(TouchAction.MouseRight, click.Update(At(0.5f, 0.5f), mouse));
        click.Update(At(0.5f, 0.5f, pressed: false), mouse);
        Assert.Equal(TouchAction.MouseLeft, click.Update(At(0.5f, 0.5f), mouse));
    }

    [Theory]
    [InlineData(0.1f, 0.9f, TouchAction.MouseLeft)]
    [InlineData(0.49f, 0.1f, TouchAction.MouseLeft)]
    [InlineData(0.51f, 0.9f, TouchAction.MouseRight)]
    public void Left_and_right(float x, float y, TouchAction expected) =>
        Assert.Equal(expected, click.Update(At(x, y), new() { Layout = TouchLayout.LeftRight }));

    [Theory]
    [InlineData(0.1f, 0.1f, TouchAction.MouseLeft)]
    [InlineData(0.9f, 0.1f, TouchAction.MouseRight)]
    [InlineData(0.1f, 0.9f, TouchAction.Share)]
    [InlineData(0.9f, 0.9f, TouchAction.Options)]
    public void Corners(float x, float y, TouchAction expected) =>
        Assert.Equal(expected, click.Update(At(x, y), new() { Layout = TouchLayout.Corners }));

    [Fact]
    public void Nothing_without_a_click() =>
        Assert.Equal(TouchAction.Off, click.Update(At(0.1f, 0.1f, pressed: false), new() { Layout = TouchLayout.Corners }));

    [Fact]
    public void Sliding_during_a_click_keeps_the_zone()
    {
        var t = new TouchpadSettings { Layout = TouchLayout.LeftRight };
        click.Update(At(0.1f, 0.5f), t);
        Assert.Equal(TouchAction.MouseLeft, click.Update(At(0.9f, 0.5f), t));
        click.Update(At(0.9f, 0.5f, pressed: false), t);
        Assert.Equal(TouchAction.MouseRight, click.Update(At(0.9f, 0.5f), t));
    }

    [Fact]
    public void Click_without_a_finger_uses_the_last_place()
    {
        var t = new TouchpadSettings { Layout = TouchLayout.LeftRight };
        click.Update(At(0.9f, 0.5f, pressed: false), t);
        Assert.Equal(TouchAction.MouseRight, click.Update(At(0, 0, finger: false), t));
    }

    [Fact]
    public void Zone_replaces_the_touchpad_button()
    {
        var s = new PadState { Buttons = PadButtons.Touchpad | PadButtons.Cross };
        Assert.Equal(PadButtons.Cross | PadButtons.Options, ProfileMapper.Map(s, Profile.Default, TouchAction.Options).Buttons);
        Assert.Equal(PadButtons.Cross, ProfileMapper.Map(s, Profile.Default, TouchAction.MouseLeft).Buttons);
        Assert.Equal(PadButtons.Cross | PadButtons.Touchpad, ProfileMapper.Map(s, Profile.Default, TouchAction.Touchpad).Buttons);
        Assert.Equal((PadButtons.Cross, (short)32767), (ProfileMapper.Map(s, Profile.Default, TouchAction.R2).Buttons, ProfileMapper.Map(s, Profile.Default, TouchAction.R2).RightTrigger));
        Assert.Equal(s, ProfileMapper.Map(s, Profile.Default, null));
    }

    [Fact]
    public void Zone_action_is_not_remapped_again()
    {
        var p = new Profile { Buttons = ButtonMap.Default.With(PadInput.Options, null).With(PadInput.Cross, PadInput.Touchpad) };
        var s = new PadState { Buttons = PadButtons.Touchpad | PadButtons.Cross };
        Assert.Equal(PadButtons.Options | PadButtons.Touchpad, ProfileMapper.Map(s, p, TouchAction.Options).Buttons);
    }

    [Fact]
    public void Every_button_has_the_right_action()
    {
        foreach (var i in ButtonMap.Inputs) Assert.Equal(i.ToString(), (TouchAction.Cross + (int)i).ToString());
    }
}

public class MouseControlTests
{
    readonly FakeMouse mouse = new();
    readonly MouseControl control;
    static readonly TouchpadSettings Slide = new() { Mouse = true };
    static readonly TouchPoint Other = new(true, 0.1f, 0.1f, 1);
    static readonly GyroSettings Always = new() { Mode = GyroMode.Always }, WhileL2 = new() { Mode = GyroMode.WhileL2 };

    public MouseControlTests() => control = new MouseControl(mouse);

    static MotionSample Turn(float yaw, float pitch, double ms = 10) => new(yaw, pitch, TimeSpan.FromMilliseconds(ms));

    [Fact]
    public void Finger_moves_the_mouse_without_a_jump_at_the_start()
    {
        control.Touch(new(true, 0.5f, 0.5f), Slide);
        Assert.Equal((0, 0), (mouse.X, mouse.Y));
        control.Touch(new(true, 0.6f, 0.5f), Slide);
        Assert.Equal((100, 0), (mouse.X, mouse.Y));
        control.Touch(new(false, 0.6f, 0.5f), Slide);
        control.Touch(new(true, 0.1f, 0.1f), Slide);
        Assert.Equal((100, 0), (mouse.X, mouse.Y));
    }

    [Fact]
    public void Another_finger_does_not_make_a_jump()
    {
        control.Touch(new(true, 0.1f, 0.1f, 1), Slide);
        control.Touch(new(true, 0.9f, 0.9f, 2), Slide);
        Assert.Equal((0, 0), (mouse.X, mouse.Y));
    }

    [Fact]
    public void Two_fingers_scroll_and_the_mouse_stays()
    {
        control.Touch(new(true, 0.5f, 0.2f, 2), Slide, second: Other);
        control.Touch(new(true, 0.6f, 0.7f, 2), Slide, second: Other);
        Assert.Equal((0, 0), (mouse.X, mouse.Y));
        Assert.Equal(600, mouse.Wheel); // the page follows the fingers: down shows what is above
    }

    void Swipe(float from, float to, float fromY = 0.5f, float toY = 0.5f)
    {
        for (var i = 0; i <= 20; i++) control.Touch(new(true, from + (to - from) * i / 20, fromY + (toY - fromY) * i / 20, 2), Slide, second: Other);
        control.Touch(default, Slide);
    }

    [Fact]
    public void Two_fingers_to_the_right_go_back_once()
    {
        Swipe(0.1f, 0.9f);
        Assert.Equal(["Back down", "Back up"], mouse.Clicks);
        Assert.Equal((0, 0, 0), (mouse.X, mouse.Y, mouse.Wheel));
    }

    [Fact]
    public void Two_fingers_to_the_left_go_forward_each_time()
    {
        Swipe(0.9f, 0.5f);
        Swipe(0.9f, 0.5f);
        Assert.Equal(["Forward down", "Forward up", "Forward down", "Forward up"], mouse.Clicks);
    }

    [Fact]
    public void Slanted_scrolling_never_goes_back()
    {
        Swipe(0.3f, 0.6f, 0.1f, 0.9f);
        Assert.Empty(mouse.Clicks);
        Assert.InRange(mouse.Wheel, 900, 960);
    }

    [Fact]
    public void Small_sideways_movement_does_nothing()
    {
        Swipe(0.5f, 0.58f);
        Assert.Empty(mouse.Clicks);
        Assert.Equal(0, mouse.Wheel);
    }

    [Fact]
    public void Slow_scrolling_is_not_lost()
    {
        control.Touch(new(true, 0.5f, 0, 2), Slide, second: Other);
        for (var i = 1; i <= 100; i++) control.Touch(new(true, 0.5f, i * 0.005f, 2), Slide, second: Other);
        Assert.InRange(mouse.Wheel, 570, 600);
    }

    [Fact]
    public void Scrolling_can_be_off()
    {
        control.Touch(new(true, 0.5f, 0.2f, 2), new(), second: Other);
        control.Touch(new(true, 0.5f, 0.7f, 2), new(), second: Other);
        Assert.Equal(0, mouse.Wheel);
    }

    [Fact]
    public void Lifting_one_of_two_fingers_does_not_make_a_jump()
    {
        control.Touch(new(true, 0.9f, 0.9f, 2), Slide, second: Other);
        control.Touch(new(true, 0.1f, 0.1f, 1), Slide);
        Assert.Equal((0, 0, 0), (mouse.X, mouse.Y, mouse.Wheel));
    }

    [Fact]
    public void Touchpad_mouse_can_be_off()
    {
        control.Touch(new(true, 0.1f, 0.1f), new());
        control.Touch(new(true, 0.9f, 0.9f), new());
        Assert.Equal((0, 0), (mouse.X, mouse.Y));
    }

    [Fact]
    public void Slow_movement_is_not_lost()
    {
        control.Touch(new(true, 0, 0.5f), Slide);
        for (var i = 1; i <= 100; i++) control.Touch(new(true, i * 0.0004f, 0.5f), Slide); // 0.4 pixels each
        Assert.InRange(mouse.X, 28, 32); // without the first half millimetre, which may be a tap
    }

    [Fact]
    public void Turning_right_and_down_moves_right_and_down()
    {
        control.Gyro(Turn(-1, -1, 100), Always, 0);
        Assert.Equal((120, 120), (mouse.X, mouse.Y)); // 0.1 rad
    }

    [Fact]
    public void Gyro_follows_its_mode()
    {
        control.Gyro(Turn(-1, 0), new(), 32767);
        control.Gyro(Turn(-1, 0), WhileL2, 8000);
        Assert.Equal(0, mouse.X);
        control.Gyro(Turn(-1, 0), WhileL2, 8192);
        Assert.Equal(12, mouse.X);
    }

    [Fact]
    public void Controller_at_rest_does_not_move_the_mouse()
    {
        for (var i = 0; i < 1000; i++) control.Gyro(Turn(0.015f, -0.01f), Always, 0);
        Assert.Equal((0, 0), (mouse.X, mouse.Y));
    }

    [Fact]
    public void Gap_between_samples_does_not_make_a_jump()
    {
        control.Gyro(Turn(-1, 0, 5000), Always, 0);
        Assert.InRange(mouse.X, 0, 120);
    }

    [Fact]
    public void Buttons_are_sent_only_when_they_change()
    {
        control.Hold(MouseButtons.Left);
        control.Hold(MouseButtons.Left);
        control.Hold(MouseButtons.Right);
        control.Hold(MouseButtons.None);
        Assert.Equal(["Left down", "Left up", "Right down", "Right up"], mouse.Clicks);
    }
}

sealed class FakeMouse : IMouse
{
    readonly Lock gate = new();
    readonly List<string> clicks = [];
    public int X, Y, Wheel;
    public string[] Clicks { get { lock (gate) return [.. clicks]; } }
    public void Move(int x, int y) => (X, Y) = (X + x, Y + y);
    public void Scroll(int amount) => Wheel += amount;
    public void Button(MouseButtons button, bool down) { lock (gate) clicks.Add($"{button} {(down ? "down" : "up")}"); }
}
