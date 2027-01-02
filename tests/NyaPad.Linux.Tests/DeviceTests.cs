using NyaPad.Core;
using NyaPad.Linux.Devices;

namespace NyaPad.Linux.Tests;

public class DeviceTests
{
    static EvdevState Pad()
    {
        var s = new EvdevState();
        foreach (var axis in EvdevState.Axes) s.SetRange(axis, 0, 255);
        s.SetRange(Code.ABS_HAT0X, -1, 1);
        s.SetRange(Code.ABS_HAT0Y, -1, 1);
        foreach (ushort stick in (ushort[])[Code.ABS_X, Code.ABS_Y, Code.ABS_RX, Code.ABS_RY]) s.Apply(Code.EV_ABS, stick, 128);
        return s;
    }

    [Theory]
    [InlineData(0x130, PadButtons.Cross)]
    [InlineData(0x131, PadButtons.Circle)]
    [InlineData(0x133, PadButtons.Triangle)]
    [InlineData(0x134, PadButtons.Square)]
    [InlineData(0x136, PadButtons.L1)]
    [InlineData(0x137, PadButtons.R1)]
    [InlineData(0x13a, PadButtons.Share)]
    [InlineData(0x13b, PadButtons.Options)]
    [InlineData(0x13c, PadButtons.PS)]
    [InlineData(0x13d, PadButtons.L3)]
    [InlineData(0x13e, PadButtons.R3)]
    public void Buttons_of_a_PlayStation_controller(int code, PadButtons button)
    {
        var s = Pad();
        s.Apply(Code.EV_KEY, (ushort)code, 1);
        Assert.Equal(button, s.State.Buttons);
        s.Apply(Code.EV_KEY, (ushort)code, 0);
        Assert.Equal(PadButtons.None, s.State.Buttons);
    }

    [Fact]
    public void Sticks_and_triggers_use_their_whole_range()
    {
        var s = Pad();
        Assert.InRange(s.State.LeftX, -200, 200);
        s.Apply(Code.EV_ABS, Code.ABS_X, 0);
        s.Apply(Code.EV_ABS, Code.ABS_RY, 255);
        s.Apply(Code.EV_ABS, Code.ABS_Z, 255);
        Assert.Equal(short.MinValue, s.State.LeftX);
        Assert.Equal(short.MaxValue, s.State.RightY);
        Assert.Equal(short.MaxValue, s.State.LeftTrigger);
        Assert.Equal(0, s.State.RightTrigger);
    }

    [Fact]
    public void The_dpad_lets_go_of_the_old_side()
    {
        var s = Pad();
        s.Apply(Code.EV_ABS, Code.ABS_HAT0X, -1);
        s.Apply(Code.EV_ABS, Code.ABS_HAT0Y, 1);
        Assert.Equal(PadButtons.Left | PadButtons.Down, s.State.Buttons);
        s.Apply(Code.EV_ABS, Code.ABS_HAT0X, 1);
        s.Apply(Code.EV_ABS, Code.ABS_HAT0Y, 0);
        Assert.Equal(PadButtons.Right, s.State.Buttons);
    }

    [Fact]
    public void A_range_without_length_does_not_divide_by_zero()
    {
        var s = new EvdevState();
        s.SetRange(Code.ABS_X, 0, 0);
        s.Apply(Code.EV_ABS, Code.ABS_X, 5);
        Assert.Equal(0, s.State.LeftX);
    }

    [Fact]
    public void Games_get_only_what_changed_and_a_report_end()
    {
        var x = new XboxEvents();
        x.Next(default);
        var events = x.Next(new PadState(PadButtons.Square, 0, short.MinValue, 0, 0, short.MaxValue, 0)).ToArray();
        // Linux's Xbox driver calls X 0x133, although that is the upper button on other controllers
        Assert.Equal([(Code.EV_KEY, (ushort)0x133, 1), (Code.EV_ABS, Code.ABS_Y, -32768), (Code.EV_ABS, Code.ABS_Z, 255), (Code.EV_SYN, (ushort)0, 0)], events);
        Assert.Empty(x.Next(new PadState(PadButtons.Square, 0, short.MinValue, 0, 0, short.MaxValue, 0)));
    }

    [Theory]
    [InlineData(PadButtons.Cross, 0x130)]
    [InlineData(PadButtons.Circle, 0x131)]
    [InlineData(PadButtons.Square, 0x133)]
    [InlineData(PadButtons.Triangle, 0x134)]
    [InlineData(PadButtons.L1, 0x136)]
    [InlineData(PadButtons.R1, 0x137)]
    [InlineData(PadButtons.Share, 0x13a)]
    [InlineData(PadButtons.Options, 0x13b)]
    [InlineData(PadButtons.PS, 0x13c)]
    [InlineData(PadButtons.L3, 0x13d)]
    [InlineData(PadButtons.R3, 0x13e)]
    public void Buttons_of_the_Xbox_controller(PadButtons button, int code)
    {
        var x = new XboxEvents();
        x.Next(default);
        Assert.Contains((Code.EV_KEY, (ushort)code, 1), x.Next(new PadState(button, 0, 0, 0, 0, 0, 0)));
    }

    [Fact]
    public void The_dpad_becomes_a_hat()
    {
        var x = new XboxEvents();
        x.Next(default);
        var events = x.Next(new PadState(PadButtons.Up | PadButtons.Right, 0, 0, 0, 0, 0, 0)).ToArray();
        Assert.Contains((Code.EV_ABS, Code.ABS_HAT0X, 1), events);
        Assert.Contains((Code.EV_ABS, Code.ABS_HAT0Y, -1), events);
    }

    [Fact]
    public void Rumble_follows_the_game()
    {
        var m = new RumbleMixer();
        m.Upload(3, 0xFFFF, 0x8000, TimeSpan.Zero);
        Assert.Equal(((byte)0, (byte)0), m.At(TimeSpan.Zero)); // uploading doesn't play it
        m.Play(3, 1, TimeSpan.Zero);
        Assert.Equal(((byte)255, (byte)128), m.At(TimeSpan.FromMinutes(1))); // no length: until the game stops it
        m.Upload(3, 0x4000, 0, TimeSpan.Zero); // changed while it plays
        Assert.Equal(((byte)64, (byte)0), m.At(TimeSpan.FromMinutes(1)));
        m.Play(3, 0, TimeSpan.FromMinutes(1));
        Assert.Equal(((byte)0, (byte)0), m.At(TimeSpan.FromMinutes(1)));
    }

    [Fact]
    public void Rumble_with_a_length_ends_by_itself()
    {
        var m = new RumbleMixer();
        m.Upload(0, 0xFFFF, 0, TimeSpan.FromMilliseconds(200));
        m.Play(0, 1, TimeSpan.Zero);
        Assert.Equal(255, m.At(TimeSpan.FromMilliseconds(199)).Large);
        Assert.Equal(0, m.At(TimeSpan.FromMilliseconds(200)).Large);
    }

    [Fact]
    public void Erased_rumble_and_the_games_own_strength()
    {
        var m = new RumbleMixer();
        m.Upload(0, 0xFFFF, 0, TimeSpan.Zero);
        m.Play(0, 1, TimeSpan.Zero);
        m.Gain = 0x8000;
        Assert.Equal(128, m.At(TimeSpan.Zero).Large);
        m.Erase(0);
        Assert.Equal(0, m.At(TimeSpan.Zero).Large);
    }

    [Theory]
    [InlineData("7fdb000000000000 0 0 0 0", true)]  // buttons of a DualShock 4
    [InlineData("2420 10000 0 0 0 0", false)]       // its touchpad
    [InlineData("0", false)]                        // its motion sensor
    [InlineData("", false)]
    public void Finds_the_part_with_the_buttons(string keys, bool gamepad) => Assert.Equal(gamepad, SysInput.HasKey(keys, Code.BTN_SOUTH));

    [Fact]
    public void Reads_a_controller_from_sysfs()
    {
        using var t = new Folder();
        t.Put("event5/device/name", "Wireless Controller\n");
        t.Put("event5/device/uniq", "a4:ae:12:01:02:ff\n");
        t.Put("event5/device/id/vendor", "054c\n");
        t.Put("event5/device/id/product", "0ce6\n");
        t.Put("event5/device/id/bustype", "0005\n");
        t.Put("event5/device/capabilities/key", "7fdb000000000000 0 0 0 0\n");
        t.Put("event5/device/device/power_supply/ps-controller-battery-a4/capacity", "85\n");
        t.Put("event5/device/device/power_supply/ps-controller-battery-a4/status", "Charging\n");

        var sys = new SysInput(t.Path);
        var pad = sys.Pad("event5", 7)!;
        Assert.Equal((7u, "DualSense", "/dev/input/event5", true, "a4:ae:12:01:02:ff"), (pad.Id, pad.Name, pad.InstanceId, pad.IsBluetooth, pad.Serial));
        Assert.Equal((85, true), sys.Battery("event5"));
    }

    [Fact]
    public void Leaves_other_devices_alone()
    {
        using var t = new Folder();
        t.Put("event1/device/id/vendor", "045e\n"); // also our own virtual one
        t.Put("event1/device/id/product", "028e\n");
        t.Put("event1/device/capabilities/key", "7cdb000000000000 0 0 0 0\n");
        var sys = new SysInput(t.Path);
        Assert.Null(sys.Pad("event1", 1));
        Assert.Null(sys.Pad("event9", 1)); // gone in the meantime
        Assert.Equal((null, false), sys.Battery("event1"));
    }

    [Fact]
    public void The_permission_rule_is_only_about_virtual_controllers()
    {
        Assert.Contains("KERNEL==\"uinput\", SUBSYSTEM==\"misc\", TAG+=\"uaccess\"", Permission.Rule);
        Assert.Single(Permission.Rule.Split('\n', StringSplitOptions.RemoveEmptyEntries), l => !l.StartsWith('#'));
        Assert.DoesNotContain("'", Permission.Rule); // it goes between single quotes in a script that runs as administrator
        Assert.Contains($"> {Permission.File}", Permission.GiveScript);
        Assert.Contains($"rm -f {Permission.File}", Permission.TakeScript);
    }
}

sealed class Folder : IDisposable
{
    public string Path { get; } = Directory.CreateTempSubdirectory("nyapad-").FullName;

    public void Put(string file, string text)
    {
        var full = System.IO.Path.Combine(Path, file);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(full)!);
        File.WriteAllText(full, text);
    }

    public void Dispose() => Directory.Delete(Path, true);
}
