using NyaPad.Core;

namespace NyaPad.Tests;

public class XboxMapperTests
{
    [Theory]
    [InlineData(PadButtons.Cross, 0x1000)]
    [InlineData(PadButtons.Circle, 0x2000)]
    [InlineData(PadButtons.Square, 0x4000)]
    [InlineData(PadButtons.Triangle, 0x8000)]
    [InlineData(PadButtons.L1, 0x0100)]
    [InlineData(PadButtons.R1, 0x0200)]
    [InlineData(PadButtons.L3, 0x0040)]
    [InlineData(PadButtons.R3, 0x0080)]
    [InlineData(PadButtons.Share, 0x0020)]
    [InlineData(PadButtons.Options, 0x0010)]
    [InlineData(PadButtons.PS, 0x0400)]
    [InlineData(PadButtons.Touchpad, 0)]
    [InlineData(PadButtons.Up, 1)]
    [InlineData(PadButtons.Down, 2)]
    [InlineData(PadButtons.Left, 4)]
    [InlineData(PadButtons.Right, 8)]
    [InlineData(PadButtons.Cross | PadButtons.Up, 0x1001)]
    public void Maps_buttons(PadButtons input, int expected) =>
        Assert.Equal((ushort)expected, XboxMapper.Map(new PadState { Buttons = input }).Buttons);

    [Theory] // SDL: up is negative. XInput: up is positive.
    [InlineData(-32768, 32767)]
    [InlineData(0, 0)]
    [InlineData(32767, -32767)]
    public void Flips_stick_y(int sdl, int xinput)
    {
        var x = XboxMapper.Map(new PadState { LeftY = (short)sdl, RightY = (short)sdl });
        Assert.Equal((short)xinput, x.LeftY);
        Assert.Equal((short)xinput, x.RightY);
    }

    [Fact]
    public void Keeps_stick_x()
    {
        var x = XboxMapper.Map(new PadState { LeftX = -32768, RightX = 1234 });
        Assert.Equal(-32768, x.LeftX);
        Assert.Equal(1234, x.RightX);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(32767, 255)]
    [InlineData(-1, 0)]
    public void Scales_triggers(int sdl, int expected)
    {
        Assert.Equal(expected, XboxMapper.Map(new PadState { LeftTrigger = (short)sdl }).LeftTrigger);
        Assert.Equal(expected, XboxMapper.Map(new PadState { RightTrigger = (short)sdl }).RightTrigger);
    }
}
