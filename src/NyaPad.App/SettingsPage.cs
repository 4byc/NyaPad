using System.Windows;
using System.Windows.Controls;
using NyaPad.Core;

namespace NyaPad.App;

sealed class SettingsPage : IPage
{
    readonly CheckBox autostartBox;
    readonly Autostart autostart;
    readonly Button startButton;
    readonly TextBlock restoreResult = Ui.T("", fg: Theme.Accent2, top: 8);
    readonly UpdateCard updates;
    string? result;

    public FrameworkElement View { get; }
    public ResetCard Reset { get; }

    /// <param name="restore">Stops the engine, shows every controller again, and returns what to tell the user.</param>
    public SettingsPage(Autostart autostart, Func<string> restore, Action start, Action<string> setLanguage, Action<string> setTheme, ProfileKeeper profile, string logFolder, string version, int idleMinutes, Action<int> setIdle, bool batteryNotice, Action<bool> setBatteryNotice, bool otherPads, Action<bool> setOtherPads, UpdateCard updates)
    {
        (this.autostart, this.updates) = (autostart, updates);
        autostartBox = new CheckBox { Content = L.T("Start with Windows", "Jalan bersama Windows"), Style = (Style)Application.Current.FindResource("Check") };
        autostartBox.Click += (_, _) => autostart.Set(autostartBox.IsChecked == true);

        var restoreButton = Ui.Button(L.T("Restore controller", "Pulihkan controller"), () => result = restore());
        startButton = Ui.Button(L.T("Start again", "Mulai lagi"), () =>
        {
            result = null;
            start();
        }, primary: true);

        var languages = L.Languages.Select(l =>
        {
            var b = new RadioButton { Content = l.Name, IsChecked = l.Code == L.Code, GroupName = "language", Style = (Style)Application.Current.FindResource("Choice") };
            b.Click += (_, _) =>
            {
                if (l.Code != L.Code) setLanguage(l.Code);
            };
            return b;
        });
        var languageRow = new Choices(languages) { Margin = new Thickness(0, 5, 0, 0) };

        var idle = new Choices(AppSettings.IdleChoices.Select(minutes =>
        {
            var b = new RadioButton { Content = minutes == 0 ? L.T("Never", "Jangan") : L.T($"{minutes} min", $"{minutes} mnt"), IsChecked = minutes == idleMinutes, GroupName = "idle", Style = (Style)Application.Current.FindResource("Choice") };
            b.Click += (_, _) => setIdle(minutes);
            return b;
        })) { Margin = new Thickness(0, 10, 0, 0) };

        var lowBattery = Ui.Check(L.T("Tell me when the battery is low", "Beri tahu kalau baterai tinggal sedikit"), setBatteryNotice);
        (lowBattery.IsChecked, lowBattery.Margin) = (batteryNotice, new Thickness(0, 10, 0, 0));

        var themes = new WrapPanel { Margin = new Thickness(0, 10, 0, -8) };
        foreach (var name in Theme.Names) themes.Children.Add(ThemeButton(name, () => setTheme(name)));

        var others = Ui.Check(L.T("Use gamepads of other brands too (beta)", "Pakai juga gamepad merek lain (beta)"), setOtherPads);
        others.IsChecked = otherPads;

        Reset = new ResetCard(profile);
        View = Ui.Stack(
            Ui.Title(L.T("Settings", "Pengaturan")),
            new Columns(Ui.Stack(
            Ui.Card(Ui.Stack(Ui.Heading(L.T("Theme", "Tema")), themes)),
            Ui.Card(Ui.Stack(Ui.Heading("Language / Bahasa"), languageRow)),
            Ui.Card(Ui.Stack(Ui.Heading(L.T("Battery: turn off an unused controller", "Baterai: matikan controller yang tidak dipakai")), Ui.T(L.T("Saves battery. Bluetooth only, and not while charging. Press PS to use it again.", "Hemat baterai. Hanya untuk Bluetooth, dan tidak saat dicas. Tekan PS untuk memakainya lagi."), fg: Theme.Muted, top: 2), idle, lowBattery)), updates.View), Ui.Stack(
            Ui.Card(Ui.Stack(autostartBox, Ui.T(L.T("NyaPad is ready in the icon near the clock every time the PC starts.", "NyaPad langsung siap di ikon dekat jam setiap kali PC menyala."), fg: Theme.Muted, top: 4), Spaced(others), Ui.T(L.T("Also in Xbox mode, by cable or with their own dongle. Can yours switch between PS and Xbox? PS mode usually gives more: touchpad, motion, light and battery, if it has them.", "Termasuk yang mode Xbox, lewat kabel atau dongle bawaannya. Gamepadmu bisa ganti mode PS dan Xbox? Mode PS biasanya lebih lengkap: touchpad, gerak, lampu, dan baterai, kalau memang ada."), fg: Theme.Muted, top: 4))),
            Ui.Card(Ui.Stack(
                Ui.Heading(L.T("Controller not showing up?", "Controller tidak terlihat?")),
                Ui.T(L.T("This stops NyaPad and shows the controllers it was hiding.", "Ini menghentikan NyaPad dan memunculkan lagi controller yang disembunyikannya."), fg: Theme.Muted, top: 2),
                restoreResult,
                Ui.Buttons(restoreButton, startButton))),
            Reset.View,
            Ui.Card(Ui.Stack(
                Ui.Heading("Log"),
                Ui.T(L.T("A record of events and errors, useful when something goes wrong.", "Catatan kejadian dan error, berguna kalau ada masalah."), fg: Theme.Muted, top: 2),
                Ui.Buttons(Ui.Button(L.T("Open log folder", "Buka folder log"), () => Shell.Open(logFolder))))))),
            Ui.T($"NyaPad {version}", 13, Theme.Muted));
    }

    static CheckBox Spaced(CheckBox box)
    {
        box.Margin = new Thickness(0, 12, 0, 0);
        return box;
    }

    // A small window in the colors of the theme
    static Button ThemeButton(string name, Action choose)
    {
        var c = Theme.Sample(name);
        var parts = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        foreach (var (width, color) in new[] { (30.0, c.Card), (14.0, c.Accent), (14.0, c.Accent2) })
            parts.Children.Add(new Border { Width = width, Height = 14, CornerRadius = new CornerRadius(7), Background = color, BorderBrush = c.Border, BorderThickness = new Thickness(color == c.Card ? 1 : 0), Margin = new Thickness(3, 0, 3, 0) });
        var label = Ui.T(name, 12.5, bold: name == Theme.Name, top: 6);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        var b = Ui.Button("", choose);
        b.Content = Ui.Stack(new Border { Width = 94, Height = 32, CornerRadius = new CornerRadius(10), Background = c.Back, BorderBrush = c.Border, BorderThickness = new Thickness(1), Child = parts }, label);
        (b.Padding, b.Margin) = (new Thickness(6, 6, 6, 5), new Thickness(0, 0, 8, 8));
        if (name == Theme.Name) b.BorderBrush = Theme.Accent;
        System.Windows.Automation.AutomationProperties.SetName(b, name);
        return b;
    }

    public void Show(EngineStatus s)
    {
        Reset.Show();
        updates.Show();
        autostartBox.IsChecked = autostart.IsOn;
        restoreResult.Text = result ?? "";
        restoreResult.Show(result != null);
        var stopped = s.State is EngineState.Stopped or EngineState.Failed;
        startButton.Show(stopped);
    }
}
