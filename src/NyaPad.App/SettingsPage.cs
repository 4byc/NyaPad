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
    string? result;

    public FrameworkElement View { get; }
    public ResetCard Reset { get; }

    /// <param name="restore">Stops the engine, shows every controller again, and returns what to tell the user.</param>
    public SettingsPage(Autostart autostart, Action redoSetup, Func<string> restore, Action start, Action<string> setLanguage, ProfileKeeper profile, string logFolder, string version)
    {
        this.autostart = autostart;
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
        var languageRow = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
        foreach (var b in languages) languageRow.Children.Add(b);

        Reset = new ResetCard(profile);
        View = Ui.Stack(
            Ui.Title(L.T("Settings", "Pengaturan")),
            new Columns(Ui.Stack(
            Ui.Card(Ui.Stack(Ui.T("Language / Bahasa", 15, bold: true), languageRow)),
            Ui.Card(Ui.Stack(autostartBox, Ui.T(L.T("NyaPad is ready in the icon near the clock every time the PC starts.", "NyaPad langsung siap di ikon dekat jam setiap kali PC menyala."), fg: Theme.Muted, top: 4))),
            Ui.Card(Ui.Stack(
                Ui.T("Setup", 15, bold: true),
                Ui.T(L.T("Check the drivers, controller and buttons from the beginning.", "Cek driver, controller, dan tombol dari awal."), fg: Theme.Muted, top: 2),
                Ui.Buttons(Ui.Button(L.T("Run setup again", "Ulangi setup"), redoSetup))))), Ui.Stack(
            Ui.Card(Ui.Stack(
                Ui.T(L.T("Controller not showing up?", "Controller tidak terlihat?"), 15, bold: true),
                Ui.T(L.T("This stops NyaPad and shows the controllers it was hiding.", "Ini menghentikan NyaPad dan memunculkan lagi controller yang disembunyikannya."), fg: Theme.Muted, top: 2),
                restoreResult,
                Ui.Buttons(restoreButton, startButton))),
            Reset.View,
            Ui.Card(Ui.Stack(
                Ui.T("Log", 15, bold: true),
                Ui.T(L.T("A record of events and errors, useful when something goes wrong.", "Catatan kejadian dan error, berguna kalau ada masalah."), fg: Theme.Muted, top: 2),
                Ui.Buttons(Ui.Button(L.T("Open log folder", "Buka folder log"), () => Shell.Open(logFolder))))))),
            Ui.T($"NyaPad {version}", 12.5, Theme.Muted));
    }

    public void Show(EngineStatus s)
    {
        Reset.Show();
        autostartBox.IsChecked = autostart.IsOn;
        restoreResult.Text = result ?? "";
        restoreResult.Show(result != null);
        var stopped = s.State is EngineState.Stopped or EngineState.Failed;
        startButton.Show(stopped);
    }
}
