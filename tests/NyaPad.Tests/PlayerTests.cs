using NyaPad.Core;

namespace NyaPad.Tests;

public class PlayerTests
{
    [Fact]
    public void Trigger_report_only_touches_the_triggers()
    {
        var r = TriggerEffect.Report(new TriggerSettings { Left = TriggerMode.Heavy, Right = TriggerMode.Gun, Strength = 100 });
        Assert.Equal(47, r.Length);
        Assert.Equal(0x0C, r[0]);
        Assert.Equal([0x02, 60, 110, 255], r[10..14]);
        Assert.Equal([0x01, 0, 255], r[21..24]);
        Assert.Equal(7, r.Count(b => b != 0)); // nothing else, so rumble and light stay
    }

    [Theory]
    [InlineData(TriggerMode.Normal)]
    [InlineData(TriggerMode.Vibration)]
    public void Trigger_part_has_a_fixed_size(TriggerMode mode) => Assert.Equal(11, TriggerEffect.Bytes(mode, 50).Length);

    [Fact]
    public void Trigger_settings_edited_by_hand_are_cleaned() =>
        Assert.Equal((100, 60), ((Profile.Default with { Triggers = new() { Strength = 999 } }).Checked().Triggers.Strength, (Profile.Default with { Triggers = null! }).Checked().Triggers.Strength));

    [Theory]
    [InlineData(0x057E, @"\\?\HID#VID_057E&PID_2009#1&2&3&0000#{x}", true)] // Switch Pro
    [InlineData(0x045E, "XInput#0", false)]
    [InlineData(0x045E, @"\\?\HID#VID_045E&PID_02FF&IG_00#1#{x}", false)]
    [InlineData(0x046D, @"\\?\HID#VID_046D&PID_C21D&IG_00#1#{x}", false)] // another maker's in Xbox mode
    [InlineData(0x28DE, @"\\?\HID#VID_28DE&PID_11FF#1#{x}", false)]
    [InlineData(0x057E, "", false)]
    public void Xbox_and_virtual_gamepads_are_left_alone(int vendor, string path, bool use) => Assert.Equal(use, PadModel.CanUse((ushort)vendor, path));

    [Fact]
    public void Status_for_one_player()
    {
        var (a, b) = (new PadInfo(1, "DualShock 4", "A", false), new PadInfo(2, "DualSense", "B", true));
        var s = new EngineStatus(EngineState.Running, Pad: a, Battery: 80, Input: new PadState { LeftX = 5 }) { Players = [new(1, a, true, true, 80), new(2, b, true, true, 30), new(3, b with { Id = 3 }, false, true)] };
        Assert.Same(s, s.For(1));
        Assert.Equal((b, 30, (short)5), (s.For(2).Pad, s.For(2).Battery, s.For(2).Input.LeftX));
        var gone = s.For(3);
        Assert.Equal((null, true, (short)0), (gone.Pad, gone.WaitingForReturn, gone.Input.LeftX));
        Assert.Null(s.For(4).Pad);
    }

    [Fact]
    public void Battery_notice_says_which_player()
    {
        var alerts = new BatteryAlerts();
        EngineStatus With(params PlayerStatus[] players) => new(EngineState.Running) { Players = players };
        var one = new PlayerStatus(1, new PadInfo(1, "DualShock 4", "A", true), true, true, 80);
        var two = new PlayerStatus(2, new PadInfo(2, "DualSense", "B", true), true, true, 15);
        List<string> said = [];
        for (var i = 0; i < 30; i++) said.AddRange(alerts.Next(With(one, two), TimeSpan.FromSeconds(i)));
        Assert.StartsWith("P2 DualSense", Assert.Single(said));
        Assert.Empty(alerts.Next(With(one, two with { Connected = false }), TimeSpan.FromSeconds(31)));
    }
}
