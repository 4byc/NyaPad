using System.Windows;
using System.Windows.Controls;
using NyaPad.Core;

namespace NyaPad.App;

sealed class SettingsPage : IPage
{
    readonly CheckBox autostartBox;
    readonly Autostart autostart;
    readonly Button restoreButton, startButton;
    readonly TextBlock restoreResult = Ui.T("", fg: Theme.Accent2, top: 8);
    string? result;

    public FrameworkElement View { get; }

    /// <param name="restore">Stops the engine, shows every controller again, and returns what to tell the user.</param>
    public SettingsPage(Autostart autostart, Action redoSetup, Func<string> restore, Action start, string logFolder, string version)
    {
        this.autostart = autostart;
        autostartBox = new CheckBox { Content = "Jalan bersama Windows", Style = (Style)Application.Current.FindResource("Check") };
        autostartBox.Click += (_, _) => autostart.Set(autostartBox.IsChecked == true);

        restoreButton = Ui.Button("Pulihkan controller", () => result = restore());
        startButton = Ui.Button("Mulai lagi", () =>
        {
            result = null;
            start();
        }, primary: true);

        View = Ui.Stack(
            Ui.Title("Pengaturan"),
            Ui.Card(Ui.Stack(autostartBox, Ui.T("NyaPad langsung siap di ikon dekat jam setiap kali PC menyala.", fg: Theme.Muted, top: 4))),
            Ui.Card(Ui.Stack(
                Ui.T("Setup", 15, bold: true),
                Ui.T("Cek driver, controller, dan tombol dari awal.", fg: Theme.Muted, top: 2),
                Ui.Buttons(Ui.Button("Ulangi setup", redoSetup)))),
            Ui.Card(Ui.Stack(
                Ui.T("Controller tidak terlihat?", 15, bold: true),
                Ui.T("Ini menghentikan NyaPad dan memunculkan lagi controller yang disembunyikannya.", fg: Theme.Muted, top: 2),
                restoreResult,
                Ui.Buttons(restoreButton, startButton))),
            Ui.Card(Ui.Stack(
                Ui.T("Log", 15, bold: true),
                Ui.T("Catatan kejadian dan error, berguna kalau ada masalah.", fg: Theme.Muted, top: 2),
                Ui.Buttons(Ui.Button("Buka folder log", () => Shell.Open(logFolder))))),
            Ui.T($"NyaPad {version}", 12.5, Theme.Muted));
    }

    public void Show(EngineStatus s)
    {
        autostartBox.IsChecked = autostart.IsOn;
        restoreResult.Text = result ?? "";
        restoreResult.Show(result != null);
        var stopped = s.State is EngineState.Stopped or EngineState.Failed;
        restoreButton.Show(!stopped);
        startButton.Show(stopped);
    }
}
