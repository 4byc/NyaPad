using System.Windows;
using System.Windows.Controls;
using NyaPad.Core;

namespace NyaPad.App;

interface IPage
{
    FrameworkElement View { get; }
    void Show(EngineStatus status);
}

sealed class HomePage : IPage
{
    readonly ProfileChip chip;
    readonly ContentControl nya = new() { Focusable = false, Margin = new Thickness(0, 0, 18, 0), VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock say = Ui.T("", 18, bold: true), headline = Ui.T("", 13.5, Theme.Accent2, bold: true, top: 4), detail = Ui.T("", 13.5, Theme.Muted, top: 2);
    readonly TextBlock output = Ui.T("", 13.5, Theme.Muted, top: 2);
    readonly Button action;
    readonly TextBlock notice = Ui.T("");
    readonly Border noticeCard;
    readonly PadView pad = new() { HorizontalAlignment = HorizontalAlignment.Center };
    readonly Border padCard;
    Action onAction = () => { };
    Mood? mood;

    readonly Action restart, openSetup;
    readonly string? warning;

    public FrameworkElement View { get; }

    /// <param name="warning">Something from the start that stays true, such as settings that could not be read.</param>
    public HomePage(Action restart, Action openSetup, ProfileKeeper profile, Action openProfiles, string? warning = null)
    {
        (this.restart, this.openSetup) = (restart, openSetup);
        this.warning = warning;
        action = Ui.Button("", () => onAction(), primary: true);
        action.HorizontalAlignment = HorizontalAlignment.Left;
        action.Margin = new Thickness(0, 12, 0, 0);

        var row = new DockPanel();
        DockPanel.SetDock(nya, Dock.Left);
        row.Children.Add(nya);
        var text = Ui.Stack(say, headline, detail, output, action);
        text.VerticalAlignment = VerticalAlignment.Center;
        row.Children.Add(text);

        noticeCard = Ui.Card(notice, Theme.WarnSoft, Theme.Warn);
        padCard = Ui.Card(pad);
        chip = new ProfileChip(L.T("Home", "Utama"), profile, openProfiles);
        View = Ui.Stack(chip.View, Ui.Card(row), noticeCard, padCard);
    }

    public void Show(EngineStatus s)
    {
        chip.Show();
        if (NyaMood.For(s) is var next && next != mood)
        {
            mood = next;
            nya.Content = NyaView.Face(next, 84);
            Motion.Hop(nya);
        }
        say.Text = NyaMood.Say(s);
        headline.Text = StatusText.Headline(s);
        detail.Text = StatusText.Detail(s);
        output.Show(s.Pad != null);
        output.Text = StatusText.Output(s.Output);

        (string label, Action run)? button = s.State switch
        {
            EngineState.DriverMissing => (L.T("Open setup", "Buka setup"), openSetup),
            EngineState.Failed => (L.T("Try again", "Coba lagi"), restart),
            EngineState.Stopped => (L.T("Start", "Mulai"), restart),
            _ => null,
        };
        action.Show(button != null);
        if (button is { } b) (action.Content, onAction) = b;

        var notices = new List<string>();
        if (warning != null) notices.Add(warning);
        if (s.Problem is { } problem) notices.Add(problem);
        notices.AddRange(s.Rivals.Select(Conflict));
        notice.Text = string.Join("\n\n", notices);
        noticeCard.Show(notices.Count > 0);

        padCard.Show(s.State == EngineState.Running);
        padCard.Opacity = s.Pad == null ? 0.45 : 1;
        pad.Show(s.Input, s.Pad == null ? default : s.Light);
    }

    public static string Conflict(string program) =>
        L.T($"{program} is running and may hold the controller too, so presses can count twice. Close {program} while you use NyaPad.", $"{program} sedang jalan dan bisa ikut memegang controller, jadi tombol bisa terbaca dobel. Tutup {program} kalau kamu memakai NyaPad.");
}
