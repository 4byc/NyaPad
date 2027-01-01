using Microsoft.Win32;
using NyaPad.Core;

namespace NyaPad.Tests;

public class SetupTests
{
    static readonly EngineStatus NoPad = new(EngineState.Running);
    static readonly EngineStatus Ready = NoPad with { Pad = new PadInfo(1, "DS4", "A", false) };
    static readonly EngineStatus Rival = Ready with { Conflicts = ["DSX"] };

    public static TheoryData<EngineStatus, bool, bool, SetupStep> Steps => new()
    {
        { new EngineStatus(EngineState.DriverMissing, MissingDriver: Driver.HidHide), true, true, SetupStep.Driver },
        { new EngineStatus(EngineState.Failed, Error: "x"), true, true, SetupStep.Driver },
        { new EngineStatus(EngineState.Starting), false, false, SetupStep.Driver },
        { NoPad, false, false, SetupStep.Controller },
        { NoPad, true, true, SetupStep.Controller },
        { Rival, false, false, SetupStep.Conflicts },
        { Rival, true, false, SetupStep.Test },
        { Ready, false, false, SetupStep.Test },
        { Ready, false, true, SetupStep.Done },
        { Rival, true, true, SetupStep.Done },
    };

    [Theory, MemberData(nameof(Steps))]
    public void Next_step_is_the_first_one_not_done(EngineStatus status, bool accepted, bool passed, SetupStep step) =>
        Assert.Equal(step, SetupFlow.Next(status, accepted, passed));

    [Fact]
    public void Test_passes_after_every_face_button_and_both_sticks()
    {
        var test = new ButtonTest();
        Assert.Equal(6, test.Missing.Count);
        PadState[] inputs =
        [
            new() { Buttons = PadButtons.Cross | PadButtons.Circle }, new() { Buttons = PadButtons.Square },
            new() { Buttons = PadButtons.Triangle }, new() { LeftX = -32768 },
        ];
        foreach (var s in inputs) test.Add(s);
        Assert.False(test.Passed);
        Assert.Equal(["Right stick"], test.Missing);
        test.Add(new() { RightY = 30000 });
        Assert.True(test.Passed);
    }

    [Fact]
    public void Resting_or_drifting_sticks_do_not_count()
    {
        var test = new ButtonTest();
        test.Add(new() { LeftX = 4000, RightY = -4000 });
        Assert.Equal(6, test.Missing.Count);
    }
}

public sealed class AutostartTests : IDisposable
{
    readonly string path = @"Software\NyaPad-Test-" + Guid.NewGuid().ToString("N");
    readonly RegistryKey key;
    readonly Autostart autostart;

    public AutostartTests()
    {
        key = Registry.CurrentUser.CreateSubKey(path);
        autostart = new Autostart(key, @"C:\Program X\NyaPad.exe");
    }

    public void Dispose()
    {
        key.Dispose();
        Registry.CurrentUser.DeleteSubKeyTree(path);
    }

    [Fact]
    public void Is_off_at_first() => Assert.False(autostart.IsOn);

    [Fact]
    public void Turns_on_and_off()
    {
        autostart.Set(true);
        Assert.True(autostart.IsOn);
        Assert.Equal(@"""C:\Program X\NyaPad.exe"" --tray", key.GetValue("NyaPad"));
        autostart.Set(false);
        Assert.False(autostart.IsOn);
        Assert.Null(key.GetValue("NyaPad"));
        autostart.Set(false);
    }

    [Fact]
    public void An_old_path_counts_as_off()
    {
        new Autostart(key, @"C:\lama\NyaPad.exe").Set(true);
        Assert.False(autostart.IsOn);
        autostart.Set(true);
        Assert.True(autostart.IsOn);
    }
}
