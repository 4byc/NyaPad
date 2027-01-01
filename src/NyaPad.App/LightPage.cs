using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using NyaPad.Core;

namespace NyaPad.App;

sealed class LightPage : IPage
{
    static (string Name, Rgb Color)[] Presets =>
    [
        (L.T("Nya pink", "Pink Nya"), new(0xFF, 0x5F, 0xA2)), (L.T("Red", "Merah"), new(255, 0, 0)), (L.T("Orange", "Oranye"), new(255, 90, 0)), (L.T("Yellow", "Kuning"), new(255, 190, 0)),
        (L.T("Green", "Hijau"), new(0, 255, 0)), (L.T("Light blue", "Biru muda"), new(0, 190, 255)), (L.T("Purple", "Ungu"), new(140, 0, 255)), (L.T("White", "Putih"), new(255, 255, 255)),
    ];
    static (string Name, LightMode Mode)[] Modes =>
        [(L.T("Solid", "Tetap"), LightMode.Solid), (L.T("Breathing", "Berdenyut"), LightMode.Breathing), (L.T("Rainbow", "Pelangi"), LightMode.Rainbow)];

    readonly ProfileKeeper profile;
    readonly PadView pad = new() { MaxHeight = 190, HorizontalAlignment = HorizontalAlignment.Center };
    readonly Slider hue = Bar(L.T("Color", "Warna"), 360, 5), saturation = Bar(L.T("Saturation", "Kepekatan"), 100, 5), brightness = Bar(L.T("Brightness", "Kecerahan"), 100, 5);
    readonly TextBlock brightnessText = Ui.T("", fg: Theme.Muted);
    readonly RadioButton[] presets, modes;
    readonly CheckBox lowBattery;
    readonly Stopwatch clock = Stopwatch.StartNew();
    LightSettings? shown;
    bool filling;

    public FrameworkElement View { get; }

    public LightPage(ProfileKeeper profile)
    {
        this.profile = profile;
        presets = [.. Presets.Select(p => Radio("Swatch", "preset", p.Name, () => Set(s => s with { Color = p.Color })))];
        foreach (var (button, p) in presets.Zip(Presets))
        {
            button.Background = Ui.Brush(p.Color);
            button.ToolTip = p.Name;
        }
        modes = [.. Modes.Select(m => Radio("Choice", "mode", m.Name, () => Set(s => s with { Mode = m.Mode })))];
        foreach (var (button, m) in modes.Zip(Modes)) button.Content = m.Name;

        hue.Background = new LinearGradientBrush(new GradientStopCollection(
            Enumerable.Range(0, 7).Select(i => new GradientStop(Ui.Color(Rgb.FromHue(i * 60, 1)), i / 6.0))), 0);
        hue.ValueChanged += (_, _) => SetColor();
        saturation.ValueChanged += (_, _) => SetColor();
        brightness.ValueChanged += (_, _) => Set(s => s with { Brightness = (int)Math.Round(brightness.Value) });

        lowBattery = new CheckBox { Content = L.T("Turn red when the battery is low", "Merah kalau baterai tinggal sedikit"), Style = (Style)Application.Current.FindResource("Check"), FontSize = 13.5, Margin = new Thickness(0, 16, 0, 0) };
        lowBattery.Click += (_, _) => Set(s => s with { LowBatteryWarning = lowBattery.IsChecked == true });

        View = Ui.Stack(
            Ui.Title(L.T("Light", "Lampu")),
            Ui.Card(pad),
            Ui.Card(Ui.Stack(
                Row(L.T("Effect", "Efek"), Wrap(modes)),
                Row(L.T("Presets", "Pilihan"), Wrap(presets)),
                Row(L.T("Color", "Warna"), hue),
                Row(L.T("Saturation", "Kepekatan"), saturation),
                Row(L.T("Brightness", "Kecerahan"), brightness, brightnessText),
                lowBattery)));
    }

    public void Show(EngineStatus s)
    {
        var light = profile.Current.Light;
        if (light != shown) Fill(light);
        // Without a controller the drawing still shows what the light would do
        pad.Show(s.Input, s.Pad != null ? s.Light : LightEffect.At(light, clock.Elapsed, null, false));
    }

    void Fill(LightSettings s)
    {
        filling = true;
        var (h, sat) = s.Color.ToHue();
        // White has no hue and red is both ends of the bar: leave the slider where the user put it
        if (sat > 0 && Rgb.FromHue(hue.Value, sat) != Rgb.FromHue(h, sat)) hue.Value = h;
        if (Math.Abs(saturation.Value - sat * 100) > 0.5) saturation.Value = sat * 100;
        brightness.Value = s.Brightness;
        brightnessText.Text = s.Brightness == 0 ? L.T("Off", "Mati") : $"{s.Brightness}%";
        foreach (var (button, p) in presets.Zip(Presets)) button.IsChecked = p.Color == s.Color;
        foreach (var (button, m) in modes.Zip(Modes)) button.IsChecked = m.Mode == s.Mode;
        lowBattery.IsChecked = s.LowBatteryWarning;

        var full = Rgb.FromHue(hue.Value, 1);
        saturation.Background = new LinearGradientBrush(Colors.White, Ui.Color(full), 0);
        brightness.Background = new LinearGradientBrush(Colors.Black, Ui.Color(s.Mode == LightMode.Rainbow ? new Rgb(255, 255, 255) : s.Color), 0);
        foreach (UIElement e in (UIElement[])[hue, saturation, .. presets]) e.IsEnabled = s.Mode != LightMode.Rainbow;
        shown = s;
        filling = false;
    }

    void SetColor() => Set(s => s with { Color = Rgb.FromHue(hue.Value, saturation.Value / 100) });

    void Set(Func<LightSettings, LightSettings> change)
    {
        if (filling) return;
        profile.Change(p => p with { Light = change(p.Light) });
        Fill(profile.Current.Light);
    }

    static Slider Bar(string name, double max, double step)
    {
        var s = new Slider { Maximum = max, SmallChange = step, LargeChange = step * 2 };
        AutomationProperties.SetName(s, name);
        return s;
    }

    static RadioButton Radio(string style, string group, string name, Action click)
    {
        var b = new RadioButton { Style = (Style)Application.Current.FindResource(style), GroupName = group };
        AutomationProperties.SetName(b, name);
        b.Click += (_, _) => click();
        return b;
    }

    static WrapPanel Wrap(IEnumerable<UIElement> items)
    {
        var w = new WrapPanel();
        foreach (var i in items) w.Children.Add(i);
        return w;
    }

    static DockPanel Row(string label, UIElement control, TextBlock? value = null)
    {
        var row = new DockPanel { Margin = new Thickness(0, 5, 0, 5) };
        var name = Ui.T(label, fg: Theme.Muted);
        (name.Width, name.VerticalAlignment) = (92, VerticalAlignment.Center);
        row.Children.Add(name);
        if (value != null)
        {
            (value.Width, value.VerticalAlignment, value.TextAlignment) = (48, VerticalAlignment.Center, TextAlignment.Right);
            DockPanel.SetDock(value, Dock.Right);
            row.Children.Add(value);
        }
        row.Children.Add(control);
        return row;
    }
}
