using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using NyaPad.Core;

namespace NyaPad.App;

enum Page { Home, Pad, Profiles, Control, Setup, Settings }

partial class MainWindow : Window
{
    readonly Func<EngineStatus> status;
    Dictionary<Page, IPage> pages = [];
    readonly Dictionary<Page, Button> nav = [];
    readonly Dictionary<Page, string> names = [];
    readonly DispatcherTimer timer;
    readonly ProfileKeeper profile;
    readonly Action openSetup, nextTheme;
    ProfileBar bar = null!;
    Button size = null!;
    Page current;
    bool greeted;
    EngineStatus? told; // up to here it was read out

    /// <summary>Set before closing for real. Otherwise closing only hides the window.</summary>
    public bool Exiting { get; set; }
    public event Action? HiddenToTray;

    internal MainWindow(Func<EngineStatus> status, Dictionary<Page, IPage> pages, ProfileKeeper profile, Action openSetup, Action nextTheme)
    {
        (this.status, this.profile, this.openSetup, this.nextTheme) = (status, profile, openSetup, nextTheme);
        InitializeComponent();
        SourceInitialized += (_, _) => Theme.Frame(this);
        timer = new DispatcherTimer(TimeSpan.FromMilliseconds(33), DispatcherPriority.Render, (_, _) => Refresh(), Dispatcher);
        timer.Stop();
        // Nothing is drawn while nobody can see it
        IsVisibleChanged += (_, _) =>
        {
            RunTimer();
            Motion.Awake(IsVisible && IsActive);
            if (IsVisible) Greet();
        };
        Activated += (_, _) => Motion.Awake(IsVisible);
        Deactivated += (_, _) => Motion.Awake(false);
        Root.SizeChanged += (_, _) => FitBar();
        Side.SizeChanged += (_, _) => MovePill(nav[Place(current)], false);
        StateChanged += (_, _) =>
        {
            RunTimer();
            FitFrame();
        };
        SetPages(pages, Page.Home);
    }

    /// <summary>Replaces every page and the menu, for example after the language changed.</summary>
    internal void SetPages(Dictionary<Page, IPage> next, Page open)
    {
        pages = next;
        nav.Clear();
        Nav.Children.Clear();
        NavBottom.Children.Clear();
        AddNav(Nav, Page.Home, "\uE80F", L.T("Home", "Utama"));
        AddNav(Nav, Page.Profiles, "\uE8FD", L.T("Profiles", "Profil"));
        AddNav(NavBottom, Page.Setup, "\uE90F", "Setup", openSetup);
        AddNav(NavBottom, Page.Settings, "\uE713", L.T("Settings", "Pengaturan"));
        Brand.Children.Clear();
        var logo = new StackPanel { Orientation = Orientation.Horizontal };
        logo.Children.Add(NyaView.Face(Mood.Happy, 30));
        var name = Ui.T("NyaPad", 16, bold: true);
        name.Margin = new Thickness(10, 0, 0, 0);
        name.VerticalAlignment = VerticalAlignment.Center;
        logo.Children.Add(name);
        var brand = Motion.Press(new Button { Content = logo, Style = (Style)FindResource("NavItem"), Padding = new Thickness(8, 4, 14, 4) });
        brand.Click += (_, _) => Open(Page.Home);
        System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(brand, true); // part of it is in the strip that moves the window
        Brand.Children.Add(brand);
        brand.ToolTip = L.T("Home", "Utama");
        AutomationProperties.SetName(brand, L.T("NyaPad, go to Home", "NyaPad, ke Utama"));
        bar = new ProfileBar(profile, () => Open(Page.Home), () => Open(Page.Profiles));
        Bar.Content = bar.View;
        SetWindowButtons();
        Open(open);
    }

    internal void Open(Page page)
    {
        var changed = page != current;
        current = page;
        if (page is not (Page.Control or Page.Pad)) profile.Editing = 1; // everywhere else it is about the active profile
        PageHost.Content = pages[page].View;
        var place = Place(page);
        foreach (var (p, b) in nav) AutomationProperties.SetName(b, p == place ? L.T($"{names[p]}, open now", $"{names[p]}, sedang dibuka") : names[p]);
        MovePill(nav[place], changed);
        FitBar();
        if (changed) pages[page].Enter();

        Refresh();
    }

    // On a small home page the controllers need the room, and the profiles are in the menu too
    void FitBar() => Bar.Show(current != Page.Setup && !(current == Page.Home && Root.ActualHeight is > 0 and < 620));

    // A controller and its settings are opened from the home page, so they belong to it
    static Page Place(Page page) => page is Page.Control or Page.Pad ? Page.Home : page;

    void MovePill(Button button, bool animate)
    {
        Side.UpdateLayout();
        if (button.ActualHeight == 0) return; // not on screen yet; the sidebar says when it is
        var slot = LayoutInformation.GetLayoutSlot(button);
        Pill.Height = button.ActualHeight;
        Motion.SlideTo(Pill, ((Panel)button.Parent).TranslatePoint(default, Side).Y + slot.Y + button.Margin.Top, animate);
    }

    // The first time with the intro, later only the page comes in again
    void Greet()
    {
        if (!Motion.On) return;
        var delay = greeted ? 0 : Intro.RevealMs;
        if (!greeted) Cover.Content = new Intro(() => Cover.Content = null);
        greeted = true;
        pages[current].Enter(delay);
        Motion.Enter(bar.View, 0, 90, delay + 250);
    }

    internal Page CurrentPage => current;

    /// <summary>Changes the theme. The old look gives way through a wavy hole.</summary>
    internal void ChangeLook(Action change)
    {
        var before = Motion.On && IsVisible ? Picture() : null;
        change();
        Theme.Frame(this);
        if (before == null) return;
        Reveal reveal = null!;
        Cover.Content = reveal = new Reveal(before, System.Windows.Input.Mouse.GetPosition(Root), () =>
        {
            if (Cover.Content == reveal) Cover.Content = null;
        });
    }

    System.Windows.Media.Imaging.RenderTargetBitmap Picture()
    {
        var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(this);
        var drawing = new System.Windows.Media.DrawingVisual();
        using (var dc = drawing.RenderOpen()) dc.DrawRectangle(new System.Windows.Media.VisualBrush(Root) { ViewboxUnits = System.Windows.Media.BrushMappingMode.Absolute, Viewbox = new Rect(Root.RenderSize) }, null, new Rect(Root.RenderSize));
        var image = new System.Windows.Media.Imaging.RenderTargetBitmap((int)Math.Ceiling(Root.ActualWidth * dpi.DpiScaleX), (int)Math.Ceiling(Root.ActualHeight * dpi.DpiScaleY), dpi.PixelsPerInchX, dpi.PixelsPerInchY, System.Windows.Media.PixelFormats.Pbgra32);
        image.Render(drawing);
        image.Freeze();
        return image;
    }

    internal IPage PageOf(Page page) => pages[page];

    public void Refresh()
    {
        var now = status();
        pages[current].Show(now);
        Tell(now);
        bar.Show(atHome: current == Page.Home);
    }

    // For screen readers, on every page
    void Tell(EngineStatus now)
    {
        if (told is { } before && !ReferenceEquals(before, now) && AutomationPeer.ListenerExists(AutomationEvents.Notification) && UIElementAutomationPeer.CreatePeerForElement(this) is { } peer)
        {
            var news = StatusNews.Between(before, now).ToList();
            if (now.State != before.State && now.State is EngineState.DriverMissing or EngineState.Failed or EngineState.Stopped) news.Insert(0, $"{StatusText.Headline(now)}. {StatusText.Detail(now)}");
            foreach (var text in news) peer.RaiseNotificationEvent(AutomationNotificationKind.Other, AutomationNotificationProcessing.All, text, "status");
        }
        told = now;
    }

    void RunTimer() => timer.IsEnabled = IsVisible && WindowState != WindowState.Minimized;

    void SetWindowButtons()
    {
        WindowButtons.Children.Clear();
        size = Ui.Icon("", "", () => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized);
        var theme = Ui.Icon("\uE790", L.T("Change theme", "Ganti tema"), nextTheme);
        WindowButtons.Children.Add(theme);
        WindowButtons.Children.Add(Ui.Icon("\uE921", L.T("Minimize", "Kecilkan"), () => WindowState = WindowState.Minimized));
        WindowButtons.Children.Add(size);
        WindowButtons.Children.Add(Ui.Icon("\uE8BB", L.T("Close", "Tutup"), Close));
        foreach (Button b in WindowButtons.Children)
        {
            ((TextBlock)b.Content).FontSize = 11;
            b.Focusable = false;
            System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(b, true);
        }
        ((TextBlock)theme.Content).FontSize = 15;
        FitFrame();
    }

    void FitFrame()
    {
        var full = WindowState == WindowState.Maximized;
        // Windows places a maximized window a little outside the screen on every side
        Root.Margin = full ? new Thickness(SystemParameters.WindowResizeBorderThickness.Left + 4) : default;
        ((TextBlock)size.Content).Text = full ? "\uE923" : "\uE922";
        var name = full ? L.T("Restore size", "Kembalikan ukuran") : L.T("Maximize", "Besarkan");
        size.ToolTip = name;
        AutomationProperties.SetName(size, name);
    }

    void AddNav(Panel host, Page page, string glyph, string text, Action? open = null)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(Ui.Glyph(glyph));
        var label = Ui.T(text);
        label.Margin = new Thickness(10, 0, 0, 0);
        row.Children.Add(label);
        var button = Motion.Press(new Button { Content = row, Style = (Style)FindResource("NavItem") });
        names[page] = text;
        button.Click += (_, _) => (open ?? (() => Open(page)))();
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
