using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;

namespace NyaPad.Linux;

public sealed class App : Application
{
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        Styles.Add(Tap.FocusStyle());
    }

    /// <summary>Also gives the system's own controls, like lists and sliders, the colors of the theme.</summary>
    public static void Use(string theme)
    {
        Look.Apply(theme);
        if (Current is not { } app) return;
        app.RequestedThemeVariant = Look.P.Dark ? ThemeVariant.Dark : ThemeVariant.Light;
        var accent = ((ImmutableSolidColorBrush)Look.P.Accent).Color;
        foreach (var name in (string[])["SystemAccentColor", "SystemAccentColorDark1", "SystemAccentColorDark2", "SystemAccentColorDark3", "SystemAccentColorLight1", "SystemAccentColorLight2", "SystemAccentColorLight3"]) app.Resources[name] = accent;
        app.Resources["ComboBoxBackground"] = Look.P.BarBg;
        app.Resources["ComboBoxBackgroundPointerOver"] = Look.P.GhostHover;
        app.Resources["ComboBoxBorderBrush"] = Look.P.PadLine;
        app.Resources["ComboBoxForeground"] = Look.P.Text;
        app.Resources["ComboBoxDropDownBackground"] = Look.P.BarBg;
        app.Resources["ComboBoxItemForegroundSelected"] = Look.P.OnAccent;
        app.Resources["SliderTrackFill"] = Look.P.PadLine;
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var host = new Host(Program.Data);
            Use(host.Settings.Theme);
            var window = new MainWindow(host);
            desktop.MainWindow = window;
            desktop.Exit += (_, _) =>
            {
                host.Dispose();
                Program.Log.Write("Closed");
            };
            host.Engine.Start();
            window.Start();
        }
        base.OnFrameworkInitializationCompleted();
    }
}
