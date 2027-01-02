using System.Windows;
using System.Windows.Controls;
using NyaPad.Core;

namespace NyaPad.App;

/// <summary>The floating bar at the bottom: the active profile and its app, with the previous and next one and the home page a click away.</summary>
sealed class ProfileBar
{
    readonly ProfileKeeper profile;
    readonly TextBlock name = Ui.T("", 14, bold: true), about = Ui.T("", 13, Theme.Muted);
    readonly AppIcon icon = new(30);
    readonly Button home, previous, next;
    (ProfileSet, int, bool)? shown;

    public FrameworkElement View { get; }

    public ProfileBar(ProfileKeeper profile, Action goHome, Action openProfiles)
    {
        this.profile = profile;
        foreach (var t in (TextBlock[])[name, about]) (t.TextWrapping, t.TextTrimming) = (TextWrapping.NoWrap, TextTrimming.CharacterEllipsis);
        var text = Ui.Stack(name, about);
        (text.Width, text.VerticalAlignment, text.Margin) = (210, VerticalAlignment.Center, new Thickness(12, 0, 14, 0));
        icon.Margin = new Thickness(6, 0, 0, 0);

        home = Ui.Icon("\uE80F", L.T("Home", "Utama"), goHome);
        previous = Ui.Icon("\uE76B", L.T("Previous profile", "Profil sebelumnya"), () => Move(-1));
        next = Ui.Icon("\uE76C", L.T("Next profile", "Profil berikutnya"), () => Move(1));
        var open = Ui.Icon("\uE8FD", L.T("All profiles", "Semua profil"), openProfiles);
        ((TextBlock)open.Content).Foreground = Theme.Text;
        (open.Background, open.Width, open.Margin) = (Theme.AccentSoft, 52, new Thickness(6, 0, 6, 0));

        var row = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var e in (UIElement[])[home, icon, text, previous, open, next]) row.Children.Add(e);
        View = new Border
        {
            Child = row, Background = Theme.BarBg, BorderBrush = Theme.CardBorder, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(28), Padding = new Thickness(12, 8, 12, 8),
            Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 24, ShadowDepth = 4, Opacity = 0.45 },
        };
    }

    int Place(int id) => profile.Set.Items.ToList().FindIndex(i => i.Id == id);

    void Move(int by)
    {
        var items = profile.Set.Items;
        var at = Place(profile.Active.Id);
        profile.Select(items[(at + by + items.Count) % items.Count].Id);
    }

    public void Show(bool atHome)
    {
        home.IsEnabled = !atHome;
        var now = (profile.Set, profile.Active.Id, Live: profile.IsLive(profile.Active.Id));
        if (shown is { } s && s.Item2 == now.Id && s.Item3 == now.Live && ReferenceEquals(s.Item1, now.Set)) return;
        if (shown is { } old && old.Item2 != now.Id)
        {
            var from = Place(now.Id) > Place(old.Item2) ? 36 : -36;
            Motion.Enter(name, from);
            Motion.Enter(about, from, delayMs: 40);
        }
        shown = now;
        var p = profile.Active;
        icon.Show(Programs.Icon(p.File), now.Live);
        name.Text = p.Title;
        about.Text = OutputCard.Name(p.Profile.Output) + " · " + (now.Live ? L.T("Open now", "Sedang terbuka") : ProfilesPage.Game(p));
        previous.IsEnabled = next.IsEnabled = profile.Set.Items.Count > 1;
    }
}
