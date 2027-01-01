using NyaPad.Core;

namespace NyaPad.Tests;

public class PadModelTests
{
    [Theory]
    [InlineData(0x05C4, "DualShock 4")] // v1
    [InlineData(0x09CC, "DualShock 4")] // v2
    [InlineData(0x0BA0, "DualShock 4")] // USB wireless adapter
    [InlineData(0x0CE6, "DualSense")]
    [InlineData(0x0DF2, "DualSense Edge")]
    public void Knows_the_supported_controllers(ushort product, string name) => Assert.Equal(name, PadModel.Name(0x054C, product));

    [Theory]
    [InlineData(0x054C, 0x0268)] // DualShock 3
    [InlineData(0x045E, 0x028E)] // Xbox 360, also what NyaPad's own virtual controller says it is
    [InlineData(0x045E, 0x0CE6)] // right product number, other maker
    [InlineData(0, 0)]
    public void Leaves_other_controllers_alone(ushort vendor, ushort product) => Assert.Null(PadModel.Name(vendor, product));
}
