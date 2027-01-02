using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NyaPad.Core;

namespace NyaPad.App;

interface IPage
{
    FrameworkElement View { get; }
    void Show(EngineStatus status);

    /// <summary>The movement when the page opens.</summary>
    void Enter(int delayMs = 0) => Motion.EnterParts(View, 0, 36, delayMs);
}

/// <summary>What the home page can open.</summary>
sealed record HomeLinks(Action Restart, Action Setup, PlayerLinks Players);

sealed class HomePage : IPage
{
    readonly ContentControl nya = new() { Focusable = false, Margin = new Thickness(0, 0, 16, 0), VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock say = Ui.T("", 22, bold: true), headline = Ui.T("", 13.5, Theme.Accent2, top: 2);
    readonly Button action;
    readonly TextBlock notice = Ui.T("");
    readonly Border noticeCard;
    readonly PlayerList players;
    readonly Updates updates;
    readonly TextBlock news = Ui.T("", bold: true);
    readonly FrameworkElement newsCard;
    readonly FrameworkElement header;
    readonly HomeLinks links;
    readonly Func<string?> warning;
    Action onAction = () => { };
    Mood? mood;

    public FrameworkElement View { get; }

    /// <param name="warning">What to say about the settings file, or null.</param>
    public HomePage(HomeLinks links, Func<string?> warning, Updates updates)
    {
        (this.links, this.warning, this.updates) = (links, warning, updates);
        action = Ui.Button("", () => onAction(), primary: true);
        (action.VerticalAlignment, action.Margin) = (VerticalAlignment.Center, new Thickness(16, 0, 0, 0));

        var row = new DockPanel { Margin = new Thickness(0, 0, 0, 16) };
        DockPanel.SetDock(action, Dock.Right);
        var drift = new TranslateTransform();
        var floating = new Border { Child = nya, RenderTransform = drift };
        Motion.Alive(floating, t => drift.Y = Math.Sin(t * 2.2) * 2.5);
        DockPanel.SetDock(floating, Dock.Left);
        row.Children.Add(floating);
        row.Children.Add(action);
        var text = Ui.Stack(say, headline);
        text.VerticalAlignment = VerticalAlignment.Center;
        row.Children.Add(text);
        header = row;

        noticeCard = Ui.Card(notice, Theme.WarnSoft, Theme.Warn);

        var line = new DockPanel();
        var get = Ui.Button(L.T("Open download page", "Buka halaman unduhan"), () => UpdateCard.Open(updates));
        DockPanel.SetDock(get, Dock.Right);
        line.Children.Add(get);
        news.VerticalAlignment = VerticalAlignment.Center;
        line.Children.Add(news);
        newsCard = Ui.Card(line);

        players = new PlayerList(links.Players);
        View = Ui.Stack(header, noticeCard, newsCard, players.View);
    }

    /// <summary>Opens the question about swapping, for the sample pictures.</summary>
    public void AskSample() => players.AskSample();

    public void Enter(int delayMs = 0)
    {
        Motion.Enter(header, -40, 0, delayMs);
        players.Enter(delayMs);
    }

    public void Show(EngineStatus s)
    {
        if (NyaMood.For(s) is var nextMood && nextMood != mood)
        {
            mood = nextMood;
            nya.Content = NyaView.Face(nextMood, 64);
            Motion.Hop(nya);
        }
        say.Text = NyaMood.Say(s);
        headline.Text = s.Pad != null ? StatusText.Output(s) : $"{StatusText.Headline(s)}. {StatusText.Detail(s)}";

        (string Label, Action Run)? button = s.State switch
        {
            EngineState.DriverMissing => (L.T("Open setup", "Buka setup"), links.Setup),
            EngineState.Failed => (L.T("Try again", "Coba lagi"), links.Restart),
            EngineState.Stopped => (L.T("Start", "Mulai"), links.Restart),
            _ => null,
        };
        action.Show(button != null);
        players.Show(s);
        if (button is { } b) (action.Content, onAction) = b;

        var notices = new List<string>();
        if (warning() is { } text) notices.Add(text);
        if (s.Problem is { } problem) notices.Add(problem);
        if (s.Rivals.ToArray() is { Length: > 0 } rivals) notices.Add(Conflict(rivals));
        notice.Text = string.Join("\n\n", notices);
        noticeCard.Show(notices.Count > 0);

        if (updates.Found is { } release) news.Text = UpdateCard.Found(release);
        newsCard.Show(updates.Found != null);
    }

    public static string Conflict(params string[] programs)
    {
        var (en, id) = (string.Join(" and ", programs), string.Join(" dan ", programs));
        return L.T($"{en} may hold the controller too, so presses can count twice. Close {en} while you use NyaPad.", $"{id} bisa ikut memegang controller, jadi tombol bisa terbaca dobel. Tutup {id} selama memakai NyaPad.");
    }
}
