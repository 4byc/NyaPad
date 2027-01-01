using NyaPad.Core;

namespace NyaPad.Tests;

public class TapTests
{
    static readonly TouchpadSettings Laptop = new() { Mouse = true };
    readonly TouchClick click = new();

    TouchAction? Touch(double ms, float x = 0.5f, float y = 0.5f, bool two = false, bool pressed = false, TouchpadSettings? settings = null) =>
        click.Update(new PadState { Touch = new(true, x, y, 1), Second = new(two, 0.2f, 0.5f), Buttons = pressed ? PadButtons.Touchpad : 0 }, settings ?? Laptop, TimeSpan.FromMilliseconds(ms));

    TouchAction? Lift(double ms, TouchpadSettings? settings = null) => click.Update(default, settings ?? Laptop, TimeSpan.FromMilliseconds(ms));

    [Fact]
    public void Tap_is_a_left_click_that_lets_go_by_itself()
    {
        Assert.Equal(TouchAction.Off, Touch(1000));
        Assert.Equal(TouchAction.MouseLeft, Lift(1100));
        Assert.Equal(TimeSpan.FromMilliseconds(1280), click.Due);
        Assert.Equal(TouchAction.Off, Lift(1280));
        Assert.Null(click.Due);
    }

    [Fact]
    public void Tap_with_two_fingers_is_a_right_click_also_when_they_lift_one_by_one()
    {
        Touch(1000);
        Touch(1010, two: true);
        Touch(1090);
        Assert.Equal(TouchAction.MouseRight, Lift(1100));
    }

    [Fact]
    public void Finger_that_comes_back_after_a_tap_drags_until_it_lifts()
    {
        Touch(1000);
        Assert.Equal(TouchAction.MouseLeft, Lift(1100));
        Assert.Equal(TouchAction.MouseLeft, Touch(1200));
        Assert.Null(click.Due);
        Assert.Equal(TouchAction.MouseLeft, Touch(3000, x: 0.9f));
        Assert.Equal(TouchAction.Off, Lift(3010));
        Assert.Null(click.Due);
    }

    [Fact]
    public void Two_taps_are_two_clicks()
    {
        Touch(1000);
        Lift(1100);
        Touch(1200);
        Assert.Equal(TouchAction.Off, Lift(1260)); // lets go of the first one
        Assert.Equal(TimeSpan.FromMilliseconds(1280), click.Due);
        Assert.Equal(TouchAction.MouseLeft, Lift(1280));
        Assert.Equal(TouchAction.Off, Lift(1460));
        Assert.Null(click.Due);
    }

    [Fact]
    public void Two_fingers_after_a_tap_scroll_and_do_not_drag()
    {
        Touch(1000);
        Lift(1100);
        Touch(1200);
        Assert.Equal(TouchAction.Off, Touch(1210, two: true));
        Assert.Equal(TouchAction.Off, Touch(1400, y: 0.9f, two: true));
    }

    [Fact]
    public void Finger_that_comes_back_late_only_moves_the_mouse()
    {
        Touch(1000);
        Lift(1100);
        Assert.Equal(TouchAction.Off, Touch(1400));
        Assert.Equal(TouchAction.Off, Touch(1500, x: 0.9f));
    }

    [Fact]
    public void Pressing_during_a_drag_ends_it_with_the_press()
    {
        Touch(1000);
        Lift(1100);
        Touch(1200);
        Assert.Equal(TouchAction.MouseLeft, Touch(1300, x: 0.9f, pressed: true));
        Assert.Equal(TouchAction.Off, Touch(1400, x: 0.9f));
    }

    [Fact]
    public void Resting_finger_is_not_a_tap()
    {
        Touch(1000);
        Assert.Equal(TouchAction.Off, Lift(1300));
    }

    [Fact]
    public void Moving_finger_is_not_a_tap_even_if_it_comes_back()
    {
        Touch(1000);
        Touch(1050, x: 0.6f);
        Touch(1090);
        Assert.Equal(TouchAction.Off, Lift(1100));
    }

    [Fact]
    public void Pressing_does_not_click_twice()
    {
        Touch(1000);
        Assert.Equal(TouchAction.MouseLeft, Touch(1020, pressed: true));
        Touch(1080);
        Assert.Equal(TouchAction.Off, Lift(1100));
    }

    [Fact]
    public void Tap_in_an_area_does_what_the_area_does()
    {
        var corners = new TouchpadSettings { Layout = TouchLayout.Corners };
        Touch(1000, 0.1f, 0.9f, settings: corners);
        Assert.Equal(TouchAction.Share, Lift(1100, corners));
    }

    [Fact]
    public void Tap_can_be_off()
    {
        var off = Laptop with { Tap = false };
        Touch(1000, settings: off);
        Assert.Equal(TouchAction.Off, Lift(1100, off));
    }

    [Fact]
    public void Touchpad_that_is_a_normal_button_has_no_tap()
    {
        Touch(1000, settings: new());
        Assert.Null(Lift(1100, new()));
        Assert.Null(click.Due);
    }
}
