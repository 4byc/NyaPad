using NyaPad.Core;

namespace NyaPad.Tests;

public class LightTests
{
    static readonly Rgb Pink = new(0xFF, 0x5F, 0xA2), Red = new(255, 0, 0), Off = new(0, 0, 0);
    static Rgb At(LightSettings s, double seconds = 0, int? battery = 80, bool charging = false) =>
        LightEffect.At(s, TimeSpan.FromSeconds(seconds), battery, charging);

    [Fact]
    public void Default_is_full_blue() => Assert.Equal(new Rgb(0, 0, 255), At(Profile.Default.Light));

    [Fact]
    public void Brightness_scales_the_color() =>
        Assert.Equal(new Rgb(128, 48, 81), At(new() { Color = Pink, Brightness = 50 }));

    [Theory]
    [InlineData(LightMode.Solid)]
    [InlineData(LightMode.Breathing)]
    [InlineData(LightMode.Rainbow)]
    public void No_brightness_is_off_in_every_mode(LightMode mode)
    {
        for (var t = 0.0; t < 8; t += 0.5)
            Assert.Equal(Off, At(new() { Color = Pink, Brightness = 0, Mode = mode, LowBatteryWarning = true }, t, battery: 5));
    }

    [Fact]
    public void Breathing_takes_four_seconds_and_stays_under_the_chosen_brightness()
    {
        var s = new LightSettings { Color = Red, Brightness = 50, Mode = LightMode.Breathing };
        Assert.Equal(new Rgb(128, 0, 0), At(s));
        Assert.InRange(At(s, 2).R, 0, 10);
        Assert.Equal(At(s), At(s, 4));
        for (var t = 0.0; t < 4; t += 0.1) Assert.InRange(At(s, t).R, 0, 128);
    }

    [Fact]
    public void Rainbow_takes_eight_seconds_and_shows_different_colors()
    {
        var s = new LightSettings { Mode = LightMode.Rainbow };
        Assert.Equal(At(s), At(s, 8));
        Assert.Equal(4, new[] { 0, 2, 4, 6 }.Select(t => At(s, t)).Distinct().Count());
    }

    [Theory]
    [InlineData(15, false, true)]
    [InlineData(16, false, false)]
    [InlineData(15, true, false)]
    [InlineData(null, false, false)]
    public void Low_battery_turns_red(int? battery, bool charging, bool red)
    {
        foreach (var mode in Enum.GetValues<LightMode>())
        {
            var s = new LightSettings { Brightness = 50, Mode = mode, LowBatteryWarning = true };
            Assert.Equal(red, At(s, 3, battery, charging) == new Rgb(128, 0, 0));
        }
        Assert.Equal(new Rgb(0, 0, 255), At(new(), battery: battery, charging: charging)); // warning off
    }

    [Theory]
    [InlineData(255, 0, 0)]
    [InlineData(0, 255, 0)]
    [InlineData(0, 0, 255)]
    [InlineData(255, 255, 255)]
    [InlineData(0xFF, 0x5F, 0xA2)]
    public void Color_survives_the_trip_through_the_sliders(byte r, byte g, byte b)
    {
        var (hue, saturation) = new Rgb(r, g, b).ToHue();
        var back = Rgb.FromHue(hue, saturation);
        Assert.InRange(back.R - r, -1, 1);
        Assert.InRange(back.G - g, -1, 1);
        Assert.InRange(back.B - b, -1, 1);
    }

    [Fact]
    public void Hue_360_is_red_again() => Assert.Equal(Red, Rgb.FromHue(360, 1));
}

public sealed class ProfileStoreTests : IDisposable
{
    static readonly Profile Mine = new() { Light = new() { Color = new(1, 2, 3), Brightness = 40, Mode = LightMode.Rainbow, LowBatteryWarning = true }, Rumble = 30,
        Buttons = ButtonMap.Default.With(PadInput.Cross, PadInput.Circle).With(PadInput.L3, null), RightStick = new() { DeadZone = 12, Curve = StickCurve.Fast } };
    readonly string folder = Directory.CreateTempSubdirectory("nyapad-").FullName;
    string FilePath => Path.Combine(folder, "profil.json");
    ProfileStore Store => new(FilePath);

    public void Dispose() => Directory.Delete(folder, recursive: true);

    [Fact]
    public void Missing_file_is_the_default_without_a_problem()
    {
        var store = Store;
        Assert.Equal(Profile.Default, store.Load());
        Assert.Null(store.Problem);
    }

    [Fact]
    public void Comes_back_after_saving()
    {
        Store.Save(Mine);
        Assert.Equal(Mine, Store.Load());
        Assert.Contains("#010203", File.ReadAllText(FilePath));
        Assert.Contains("Rainbow", File.ReadAllText(FilePath));
    }

    [Theory]
    [InlineData("{ half")]
    [InlineData("null")]
    [InlineData("""{ "Light": { "Color": "pink" } }""")]
    [InlineData("""{ "Light": { "Mode": "Disco" } }""")]
    [InlineData("""{ "Buttons": { "Cross": "Jump" } }""")]
    [InlineData("""{ "Touchpad": { "TopLeft": 99 } }""")]
    public void Damaged_file_becomes_the_default_and_is_kept(string content)
    {
        File.WriteAllText(FilePath, content);
        var store = Store;
        Assert.Equal(Profile.Default, store.Load());
        Assert.NotNull(store.Problem);
        Assert.Equal(content, File.ReadAllText(FilePath + ".bad"));
    }

    [Fact]
    public void Locked_file_is_not_lost()
    {
        Store.Save(Mine);
        var before = File.ReadAllText(FilePath);
        var store = Store;
        using (File.Open(FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.Equal(Profile.Default, store.Load());
        Assert.NotNull(store.Problem);
        Assert.Equal(before, File.ReadAllText(FilePath));

        store.Save(Profile.Default); // the user changes something later
        Assert.Equal(before, File.ReadAllText(FilePath + ".bad"));
    }

    [Theory]
    [InlineData("""{ "Light": { "Brightness": 900 } }""", 100)]
    [InlineData("""{ "Light": { "Brightness": -5 } }""", 0)]
    [InlineData("""{ "Light": null }""", 100)]
    [InlineData("""{ "Baru": 1, "Light": { "Kilau": true } }""", 100)]
    public void Odd_values_are_made_usable(string content, int brightness)
    {
        File.WriteAllText(FilePath, content);
        var store = Store;
        Assert.Equal(brightness, store.Load().Light.Brightness);
        Assert.Null(store.Problem);
    }

    [Fact]
    public void Odd_control_values_are_made_usable()
    {
        File.WriteAllText(FilePath, """{ "Buttons": null, "LeftStick": { "DeadZone": 95 }, "RightStick": null, "Rumble": 300, "Touchpad": { "Speed": 0 }, "Gyro": null }""");
        var p = Store.Load();
        Assert.Equal(new Profile { LeftStick = new() { DeadZone = 40 }, Touchpad = new() { Speed = 1 } }, p);
    }
}
