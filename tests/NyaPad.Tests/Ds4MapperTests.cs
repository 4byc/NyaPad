using NyaPad.Core;

namespace NyaPad.Tests;

public class Ds4MapperTests
{
    const int NoDirection = 8;

    [Theory]
    [InlineData(PadButtons.Square, 0x0010)]
    [InlineData(PadButtons.Cross, 0x0020)]
    [InlineData(PadButtons.Circle, 0x0040)]
    [InlineData(PadButtons.Triangle, 0x0080)]
    [InlineData(PadButtons.L1, 0x0100)]
    [InlineData(PadButtons.R1, 0x0200)]
    [InlineData(PadButtons.Share, 0x1000)]
    [InlineData(PadButtons.Options, 0x2000)]
    [InlineData(PadButtons.L3, 0x4000)]
    [InlineData(PadButtons.R3, 0x8000)]
    [InlineData(PadButtons.Cross | PadButtons.R1, 0x0220)]
    public void Maps_buttons(PadButtons input, int expected) =>
        Assert.Equal(expected | NoDirection, Ds4Mapper.Map(new PadState { Buttons = input }).Buttons);

    [Theory]
    [InlineData(PadButtons.None, NoDirection)]
    [InlineData(PadButtons.Up, 0)]
    [InlineData(PadButtons.Up | PadButtons.Right, 1)]
    [InlineData(PadButtons.Right, 2)]
    [InlineData(PadButtons.Right | PadButtons.Down, 3)]
    [InlineData(PadButtons.Down, 4)]
    [InlineData(PadButtons.Down | PadButtons.Left, 5)]
    [InlineData(PadButtons.Left, 6)]
    [InlineData(PadButtons.Left | PadButtons.Up, 7)]
    [InlineData(PadButtons.Up | PadButtons.Down, NoDirection)] // possible after remapping
    [InlineData(PadButtons.Up | PadButtons.Down | PadButtons.Left, 6)]
    public void Maps_the_eight_directions(PadButtons input, int expected) =>
        Assert.Equal(expected, Ds4Mapper.Map(new PadState { Buttons = input }).Buttons);

    [Theory]
    [InlineData(PadButtons.PS, 1)]
    [InlineData(PadButtons.Touchpad, 2)]
    public void Maps_special_buttons(PadButtons input, int expected) =>
        Assert.Equal(expected, Ds4Mapper.Map(new PadState { Buttons = input }).Special);

    [Theory]
    [InlineData(-32768, 0)]
    [InlineData(0, 128)]
    [InlineData(32767, 255)]
    public void Scales_sticks(int from, int expected)
    {
        var v = (short)from;
        var s = Ds4Mapper.Map(new PadState { LeftX = v, LeftY = v, RightX = v, RightY = v });
        Assert.Equal((expected, expected, expected, expected), ((int)s.LeftX, (int)s.LeftY, (int)s.RightX, (int)s.RightY));
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(16384, 127, 0x0400)]
    [InlineData(32767, 255, 0x0400)]
    public void Triggers_are_analog_and_a_button(int from, int value, int button)
    {
        var l = Ds4Mapper.Map(new PadState { LeftTrigger = (short)from });
        var r = Ds4Mapper.Map(new PadState { RightTrigger = (short)from });
        Assert.Equal((value, button | NoDirection), ((int)l.LeftTrigger, (int)l.Buttons));
        Assert.Equal((value, button * 2 | NoDirection), ((int)r.RightTrigger, (int)r.Buttons));
    }

    // 05, what is set (1 = motors), 0, 0, small motor, large motor, light
    [Theory]
    [InlineData(new byte[] { 5, 0xFF, 0, 0, 10, 200, 1, 2, 3 }, 200, 10)]
    [InlineData(new byte[] { 5, 0x01, 0, 0, 0, 0 }, 0, 0)]
    public void Reads_rumble_from_a_game(byte[] report, int large, int small) =>
        Assert.Equal(((byte)large, (byte)small), Ds4Mapper.Rumble(report));

    [Theory]
    [InlineData(new byte[] { 5, 0x02, 0, 0, 10, 200, 1, 2, 3 })] // only the light
    [InlineData(new byte[] { 2, 0xFF, 0, 0, 10, 200 })]
    [InlineData(new byte[] { 5, 0xFF })]
    [InlineData(new byte[0])]
    public void Other_messages_are_not_rumble(byte[] report) => Assert.Null(Ds4Mapper.Rumble(report));
}
