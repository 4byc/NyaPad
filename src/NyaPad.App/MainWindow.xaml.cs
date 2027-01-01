using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using NyaPad.Core;

namespace NyaPad.App;

enum Page { Home, Profiles, Light, Control, Setup, Settings }

partial class MainWindow : Window
{
    readonly Func<EngineStatus> status;
    Dictionary<Page, IPage> pages = [];
    readonly Dictionary<Page, Button> nav = [];
    readonly DispatcherTimer timer;
    Page current;

    /// <summary>Set before closing for real. Otherwise closing only hides the window.</summary>
    public bool Exiting { get; set; }
    public event Action? HiddenToTray;

    internal MainWindow(Func<EngineStatus> status, Dictionary<Page, IPage> pages)
    {
        this.status = status;
        InitializeComponent();
        Brand.Children.Add(NyaView.Face(Mood.Happy, 30));
        var name = Ui.T("NyaPad", 16, bold: true);
        name.Margin = new Thickness(10, 0, 0, 0);
        name.VerticalAlignment = VerticalAlignment.Center;
        Brand.Children.Add(name);

        SourceInitialized += (_, _) => Theme.DarkTitleBar(this);
        timer = new DispatcherTimer(TimeSpan.FromMilliseconds(33), DispatcherPriority.Render, (_, _) => Refresh(), Dispatcher);
        timer.Stop();
        // Nothing is drawn while nobody can see it
        IsVisibleChanged += (_, _) => RunTimer();
        StateChanged += (_, _) => RunTimer();
        SetPages(pages, Page.Home);
    }

    /// <summary>Replaces every page and the menu, for example after the language changed.</summary>
    internal void SetPages(Dictionary<Page, IPage> next, Page open)
    {
        pages = next;
        nav.Clear();
        Nav.Children.Clear();
        NavBottom.Children.Clear();
        AddNav(Nav, Page.Home, "\uE7FC", L.T("Home", "Utama"));
        AddNav(Nav, Page.Profiles, "\uE8FD", L.T("Profiles", "Profil"));
        AddNav(Nav, Page.Light, "\uEA80", L.T("Light", "Lampu"));
        AddNav(Nav, Page.Control, "\uE9E9", L.T("Controls", "Kontrol"));
        AddNav(NavBottom, Page.Settings, "\uE713", L.T("Settings", "Pengaturan"));
        Open(open);
    }

    internal void Open(Page page)
    {
        var changed = page != current;
        current = page;
        PageHost.Content = pages[page].View;
        foreach (var (p, button) in nav) button.Background = p == page ? Theme.NavSelected : System.Windows.Media.Brushes.Transparent;
        if (changed) Motion.Enter(PageHost, 0, 16);
        Refresh();
    }

    internal IPage PageOf(Page page) => pages[page];

    public void Refresh() => pages[current].Show(status());

    void RunTimer() => timer.IsEnabled = IsVisible && WindowState != WindowState.Minimized;

    void AddNav(Panel host, Page page, string glyph, string text)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(Ui.Glyph(glyph));
        var label = Ui.T(text);
        label.Margin = new Thickness(10, 0, 0, 0);
        row.Children.Add(label);
        var button = Motion.Press(new Button { Content = row, Style = (Style)FindResource("NavItem") });
        System.Windows.Automation.AutomationProperties.SetName(button, text);
        button.Click += (_, _) => Open(page);
        nav[page] = button;
        host.Children.Add(button);
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (Exiting) return;
        e.Cancel = true;
        Hide();
        HiddenToTray?.Invoke();
    }
}
