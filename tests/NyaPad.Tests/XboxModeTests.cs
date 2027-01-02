using NyaPad.Core;

namespace NyaPad.Tests;

public class XboxModeTests
{
    // Read from a virtual controller with these values set: A, LT 33, RT 44, sticks 1111 2222 3333 4444
    static readonly byte[] Known = Convert.FromHexString("03010100FF080000000014001033441111222233334444000000000000");

    [Fact]
    public void Report_is_understood()
    {
        var s = XusbReport.Parse(Known)!.Value;
        Assert.Equal(PadButtons.Cross, s.Buttons);
        Assert.Equal((0x1111, ~0x2222, 0x3333, ~0x4444), (s.LeftX, s.LeftY, s.RightX, s.RightY));
        Assert.Equal((0x33 * 32767 / 255, 0x44 * 32767 / 255), (s.LeftTrigger, s.RightTrigger));
    }

    [Fact]
    public void Nothing_behind_the_dongle_is_no_state()
    {
        var off = Known.ToArray();
        off[2] = 0;
        Assert.Null(XusbReport.Parse(off));
        Assert.Null(XusbReport.Parse(Known.AsSpan(0, 10)));
    }

    [Theory]
    [InlineData(0x0001, PadButtons.Up)]
    [InlineData(0x0010, PadButtons.Options)]
    [InlineData(0x0020, PadButtons.Share)]
    [InlineData(0x0200, PadButtons.R1)]
    [InlineData(0x0400, PadButtons.PS)]
    [InlineData(0x8000, PadButtons.Triangle)]
    public void Buttons(int bits, PadButtons button)
    {
        var r = Known.ToArray();
        (r[11], r[12]) = ((byte)bits, (byte)(bits >> 8));
        Assert.Equal(button, XusbReport.Parse(r)!.Value.Buttons);
    }

    sealed class Hider : IDeviceHider
    {
        public readonly List<string> Hidden = [];
        public string? Fails;
        public void Hide(string id)
        {
            if (id == Fails) throw new HideFailedException("no", new Exception());
            Hidden.Add(id);
        }
        public void Unhide(string id) => Hidden.Remove(id);
    }

    [Fact]
    public void All_parts_are_hidden_and_shown_again_also_after_unplugging()
    {
        var (inner, plugged) = (new Hider(), true);
        var hider = new GroupHider(inner, id => plugged && id == "X" ? ["X1", "X2"] : []);
        hider.Hide("X");
        hider.Hide("DS4");
        Assert.Equal(["X", "X1", "X2", "DS4"], inner.Hidden);
        plugged = false;
        hider.Unhide("X");
        Assert.Equal(["DS4"], inner.Hidden);
        hider.Unhide("DS4");
        Assert.Empty(inner.Hidden);
    }

    [Fact]
    public void A_part_that_cannot_be_hidden_leaves_nothing_hidden()
    {
        var inner = new Hider { Fails = "X2" };
        Assert.Throws<HideFailedException>(() => new GroupHider(inner, _ => ["X1", "X2"]).Hide("X"));
        Assert.Empty(inner.Hidden);
    }
}
