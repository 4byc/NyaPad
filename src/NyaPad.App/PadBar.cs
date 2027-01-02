using System.Windows;
using System.Windows.Controls;
using NyaPad.Core;

namespace NyaPad.App;

/// <summary>The bar at the bottom of a controller's pages: which one is open, and the previous and next one a click away. It never changes a profile.</summary>
sealed class PadBar
{
    readonly ProfileKeeper profile;
    readonly TextBlock name = Ui.T("", 14, bold: true), about = Ui.T("", 13, Theme.Muted);
    readonly PadView drawing = new() { Width = 54, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
    readonly Button previous, next;
    PlayerStatus[] players = [];

    public FrameworkElement View { get; }

    /// <param name="moved">After another controller was chosen: 1 for the next one, -1 for the one before.</param>
    public PadBar(ProfileKeeper profile, Action<int> moved)
    {
        this.profile = profile;
        foreach (var t in (TextBlock[])[name, about]) (t.TextWrapping, t.TextTrimming) = (TextWrapping.NoWrap, TextTrimming.CharacterEllipsis);
        var text = Ui.Stack(name, about);
        (text.Width, text.VerticalAlignment, text.Margin) = (220, VerticalAlignment.Center, new Thickness(14, 0, 14, 0));
        previous = Ui.Icon("\uE76B", "", () => Move(-1));
        next = Ui.Icon("\uE76C", "", () => Move(1));

        var row = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var e in (UIElement[])[previous, drawing, text, next]) row.Children.Add(e);
        View = new Border
        {
            Child = row, Background = Theme.BarBg, BorderBrush = Theme.CardBorder, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(28), Padding = new Thickness(12, 8, 12, 8),
            Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 24, ShadowDepth = 4, Opacity = 0.45 },
        };

        void Move(int by)
        {
            if (Beside(by) is not { } to) return;
            profile.Editing = to.Number;
            Motion.Enter(name, by * 36);
            Motion.Enter(about, by * 36, delayMs: 40);
            moved(by);
        }
    }

    // The one after the last is the first. The open one may have left the list.
    PlayerStatus? Beside(int by) => players.Length == 0 ? null
        : by > 0 ? players.FirstOrDefault(p => p.Number > profile.Editing) ?? players[0]
        : players.LastOrDefault(p => p.Number < profile.Editing) ?? players[^1];

    /// <summary>Whether there is another controller to go to.</summary>
    public bool Show(EngineStatus s)
    {
        players = [.. s.Players.OrderBy(p => p.Number)];
        if (!players.Any(p => p.Number != profile.Editing)) return false;
        var now = players.FirstOrDefault(p => p.Number == profile.Editing);
        name.Text = now == null ? $"P{profile.Editing}" : $"P{now.Number} · {now.Pad.Name}";
        var edited = profile.Edited;
        about.Text = L.T("Profile ", "Profil ") + edited.Title + " · " + OutputCard.Name(edited.Profile.Output);
        drawing.For(now?.Pad);
        drawing.Show(now?.Input ?? default, default);
        drawing.Opacity = now is { Connected: true } ? 1 : 0.4;
        if (Beside(-1) is { } before) previous.Call(L.T($"Previous controller: P{before.Number} {before.Pad.Name}", $"Controller sebelumnya: P{before.Number} {before.Pad.Name}"));
        if (Beside(1) is { } after) next.Call(L.T($"Next controller: P{after.Number} {after.Pad.Name}", $"Controller berikutnya: P{after.Number} {after.Pad.Name}"));
        return true;
    }
}
