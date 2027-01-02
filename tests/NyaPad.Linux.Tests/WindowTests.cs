using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NyaPad.Core;
using NyaPad.Linux.Devices;

namespace NyaPad.Linux.Tests;

/// <summary>Opens the real window without a screen and without a controller. Set NYA_PICTURES to a folder to keep the pictures.</summary>
public sealed class WindowTests : IDisposable
{
    public static class Setup
    {
        public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UseSkia().WithInterFont().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
    }

    static readonly Lazy<HeadlessUnitTestSession> Session = new(() => HeadlessUnitTestSession.StartNew(typeof(Setup)));
    static readonly string[] Pages = ["Home", "Buttons", "Sticks", "Settings"];
    static readonly PadInfo Pad = new(1, "DualShock 4", "/dev/input/event5", true, 0) { HasLight = false, HasMotion = false };
    static readonly PadState Input = new(PadButtons.Cross | PadButtons.Up | PadButtons.R1, 15000, -9000, 0, 0, 12000, 32767);
    static readonly EngineStatus Playing = new(EngineState.Running, Pad: Pad, Battery: 85, Input: Input, DelayMs: 0.4);

    readonly Folder folder = new();

    public void Dispose()
    {
        L.Use("en");
        folder.Dispose();
    }

    Task On(Action<Host> work, string lang = "en", string theme = "Midnight") => Session.Value.Dispatch(() =>
    {
        Motion.Allowed = false;
        using var host = new Host(folder.Path);
        L.Use(lang);
        App.Use(theme);
        work(host);
        return 0;
    }, CancellationToken.None);

    static MainWindow Open(Host host, EngineStatus s, string page = "Home")
    {
        var w = new MainWindow(host);
        w.Show();
        w.Show(s);
        w.Open(page);
        Dispatcher.UIThread.RunJobs();
        return w;
    }

    static void Picture(Window w, string name)
    {
        Dispatcher.UIThread.RunJobs();
        using var frame = w.CaptureRenderedFrame();
        Assert.NotNull(frame);
        if (Environment.GetEnvironmentVariable("NYA_PICTURES") is { Length: > 0 } to) Save(frame, Path.Combine(to, name + ".png"));

#pragma warning disable CS0618 // the new way only adds options
        static void Save(Avalonia.Media.Imaging.Bitmap b, string file) => b.Save(file);
#pragma warning restore CS0618
    }

    static string Words(Window w) => string.Join("\n", w.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text));
    static void Press(Window w, string name) => Parts<Tap>(w).First(t => AutomationProperties.GetName(t) == name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    static IEnumerable<T> Parts<T>(Window w) where T : Control => w.GetVisualDescendants().OfType<T>();

    [Theory]
    [InlineData("en", "Midnight")]
    [InlineData("id", "Ember")]
    [InlineData("en", "Classic")]
    public Task Every_page_fits_without_scrolling(string lang, string theme) => On(host =>
    {
        foreach (var page in Pages)
        {
            var w = Open(host, Playing, page);
            Picture(w, $"{lang}-{theme}-{page}");
            var scroll = Parts<ScrollViewer>(w).First();
            if (page != "Settings") Assert.True(scroll.Extent.Height <= scroll.Viewport.Height + 1, $"{page}: {scroll.Extent.Height} > {scroll.Viewport.Height}");
            w.Close();
        }
    }, lang, theme);

    [Fact]
    public Task Home_tells_what_is_connected() => On(host =>
    {
        var w = Open(host, new EngineStatus(EngineState.Running));
        Assert.Contains("Waiting for a controller", Words(w));
        Picture(w, "waiting");
        w.Show(Playing);
        Assert.Contains("DualShock 4 connected", Words(w));
        Assert.Contains("85%", Words(w));
        Assert.Contains("0.4 ms", Words(w));
        w.Close();
    });

    [Fact]
    public Task Without_permission_home_explains_and_asks() => On(host =>
    {
        var w = Open(host, new EngineStatus(EngineState.DriverMissing, MissingDriver: Driver.Uinput));
        Picture(w, "permission");
        Assert.Contains(Permission.File, string.Join("\n", Parts<SelectableTextBlock>(w).Select(t => t.Text)));
        Assert.Contains(Parts<Tap>(w), t => AutomationProperties.GetName(t) == "Give permission");
        w.Close();
    });

    [Fact]
    public Task An_error_offers_to_try_again() => On(host =>
    {
        var w = Open(host, new EngineStatus(EngineState.Failed, Error: "virtual controller: No such device"));
        Assert.Contains("No such device", Words(w));
        Assert.Contains(Parts<Tap>(w), t => AutomationProperties.GetName(t) == "Try again");
        w.Close();
    });

    [Fact]
    public Task A_changed_button_reaches_the_profile_and_comes_back() => On(host =>
    {
        var w = Open(host, Playing, "Buttons");
        var cross = Parts<ComboBox>(w).First(c => AutomationProperties.GetName(c) == "Cross acts as");
        Assert.Equal("A", cross.SelectedItem);
        cross.SelectedItem = "B";
        Assert.Equal(PadInput.Circle, host.Keeper.Current.Buttons[PadInput.Cross]);
        Assert.Equal(PadInput.Circle, host.Engine.Profile.Buttons[PadInput.Cross]);
        cross.SelectedItem = "Nothing";
        Assert.Null(host.Keeper.Current.Buttons[PadInput.Cross]);
        host.Keeper.Flush();
        using (var again = new Host(folder.Path)) Assert.Null(again.Keeper.Current.Buttons[PadInput.Cross]);
        Press(w, "Reset");
        Assert.Equal(ButtonMap.Default, host.Keeper.Current.Buttons);
        Assert.Equal("A", cross.SelectedItem);
        w.Close();
    });

    [Fact]
    public Task Sticks_and_rumble_change_the_profile() => On(host =>
    {
        var w = Open(host, Playing, "Sticks");
        Parts<Slider>(w).First(s => AutomationProperties.GetName(s) == "Right stick: dead zone").Value = 12;
        Parts<Slider>(w).First(s => AutomationProperties.GetName(s) == "Rumble strength").Value = 40;
        Press(w, "Fast"); // the first one is the left stick's
        var p = host.Keeper.Current;
        Assert.Equal((0, StickCurve.Fast, 12, StickCurve.Linear, 40), (p.LeftStick.DeadZone, p.LeftStick.Curve, p.RightStick.DeadZone, p.RightStick.Curve, p.Rumble));
        w.Close();
    });

    [Fact]
    public Task Theme_and_language_change_at_once_and_stay() => On(host =>
    {
        var w = Open(host, Playing, "Settings");
        Press(w, "Ocean");
        Dispatcher.UIThread.RunJobs();
        Press(w, "Bahasa Indonesia");
        Dispatcher.UIThread.RunJobs();
        Assert.Contains("Pengaturan", Words(w));
        Assert.Equal("Ocean", Look.Name);
        var saved = AppSettings.Load(Path.Combine(folder.Path, "settings.json"));
        Assert.Equal(("id", "Ocean"), (saved.Language, saved.Theme));
        w.Close();
    });

    [Fact]
    public Task Everything_to_press_has_a_name() => On(host =>
    {
        foreach (var page in Pages)
        {
            var w = Open(host, Playing, page);
            foreach (var c in Parts<Control>(w).Where(c => c is Tap or ComboBox || c is Slider)) Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(c)), $"{page}: {c}");
            w.Close();
        }
    });

    [Fact]
    public void Only_xbox_mode_even_when_a_file_says_otherwise()
    {
        folder.Put("profiles.json", """{"Selected":0,"Items":[{"Id":0,"Name":"","Profile":{"Output":"Native","Rumble":50}}]}""");
        using var host = new Host(folder.Path);
        Assert.Equal((OutputMode.Xbox, 50), (host.Engine.Profile.Output, host.Engine.Profile.Rumble));
    }
}
