using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Shapes;
using NyaPad.Core;

namespace NyaPad.App;

/// <summary>What the list of players can do. Color is null for the color of the profile.</summary>
sealed record PlayerLinks(Action<uint, int> Number, Action<uint> Shake, Action<uint> Disconnect, Func<int, Rgb?> Color, Action<int, Rgb?> SetColor, ProfileKeeper Profiles, Action<int> Open);

/// <summary>The connected controllers as a tree: which player each one is. A click opens the page of that controller.</summary>
sealed class PlayerList
{
    static (string Name, Rgb Color)[] Colors =>
    [
        (L.T("Blue", "Biru"), new(0, 0, 255)), (L.T("Red", "Merah"), new(255, 0, 0)), (L.T("Green", "Hijau"), new(0, 255, 0)), (L.T("Pink", "Pink"), new(255, 0, 160)),
        (L.T("Yellow", "Kuning"), new(255, 200, 0)), (L.T("Cyan", "Cyan"), new(0, 200, 255)), (L.T("Purple", "Ungu"), new(130, 0, 255)), (L.T("White", "Putih"), new(255, 255, 255)),
    ];

    readonly PlayerLinks links;
    readonly TextBlock title = Ui.T("", 15, bold: true);
    readonly StackPanel tree = new() { Margin = new Thickness(0, 6, 0, 0) };
    readonly List<Row> rows = [];

    public FrameworkElement View { get; }

    public PlayerList(PlayerLinks links)
    {
        this.links = links;
        View = Ui.Stack(title, tree);
    }

    public void Enter(int delayMs)
    {
        foreach (UIElement row in tree.Children) Motion.Enter(row, 0, 50, delayMs += 90, 0.92);
    }

    public void Show(EngineStatus s)
    {
        // Without a controller the settings can still be opened
        var players = s.Players.Count > 0 ? s.Players : Nobody;
        title.Text = s.Players.Count == 0 ? L.T("No controller yet", "Belum ada controller") : L.T($"{s.Players.Count} controller{(s.Players.Count == 1 ? "" : "s")}", $"{s.Players.Count} controller");
        // Existing rows stay, so that a click or an open list is not lost
        if (!rows.Select(r => (r.Number, r.Pad)).SequenceEqual(players.Select(p => (p.Number, p.Pad.Id))))
        {
            rows.Clear();
            tree.Children.Clear();
            foreach (var p in players)
            {
                var row = new Row(p, [.. players.Select(o => o.Number)], p == players[^1], links);
                rows.Add(row);
                tree.Children.Add(row.View);
            }
        }
        foreach (var (row, p) in rows.Zip(players)) row.Show(p, links.Color(p.Number), links.Profiles);
    }

    static readonly PlayerStatus[] Nobody = [new(1, new PadInfo(uint.MaxValue, "", "", false), false, true)];

    sealed class Row
    {
        readonly TextBlock name = Ui.T("", 17, bold: true), about = Ui.T("", 13, Theme.Muted, top: 1);
        readonly Button body, color, shake, off;
        readonly PadView drawing = new() { Width = 92, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
        readonly Ellipse dot = new() { Width = 16, Height = 16, StrokeThickness = 1.5, Stroke = Theme.Muted };

        public int Number { get; }
        public uint Pad { get; }
        public FrameworkElement View { get; }

        public Row(PlayerStatus p, int[] numbers, bool last, PlayerLinks links)
        {
            (Number, Pad) = (p.Number, p.Pad.Id);
            var number = Ui.Pick(L.T("Player number", "Nomor pemain"), numbers.Select(n => $"P{n}"), i =>
            {
                if (numbers[i] != Number) links.Number(Pad, numbers[i]);
            });
            number.SelectedIndex = Array.IndexOf(numbers, Number);
            (number.Width, number.VerticalAlignment, number.Margin) = (66, VerticalAlignment.Center, new Thickness(0, 0, 16, 0));
            number.IsEnabled = numbers.Length > 1;
            number.ToolTip = L.T("Choose another number to swap with that player.", "Pilih nomor lain untuk bertukar dengan pemain itu.");

            color = Ui.Icon("", L.T("Light color", "Warna lampu"), () => links.SetColor(Number, Next(links.Color(Number))));
            color.Content = dot;
            shake = Ui.Icon("\uE877", L.T("Shake it to find it", "Getarkan untuk mencarinya"), () => links.Shake(Pad));
            off = Ui.Icon("\uE7E8", L.T("Disconnect", "Putuskan"), () => links.Disconnect(Pad));

            var line = new DockPanel();
            var actions = new StackPanel { Orientation = Orientation.Horizontal };
            var more = Ui.Glyph("\uE76C", 14);
            (more.Margin, more.VerticalAlignment) = (new Thickness(10, 0, 0, 0), VerticalAlignment.Center);
            foreach (var b in (UIElement[])[color, shake, off, more]) actions.Children.Add(b);
            actions.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(actions, Dock.Right);
            DockPanel.SetDock(drawing, Dock.Left);
            DockPanel.SetDock(number, Dock.Left);
            line.Children.Add(number);
            line.Children.Add(actions);
            line.Children.Add(drawing);
            foreach (var t in (TextBlock[])[name, about]) (t.TextWrapping, t.TextTrimming) = (TextWrapping.NoWrap, TextTrimming.CharacterEllipsis);
            var text = Ui.Stack(name, about);
            text.VerticalAlignment = VerticalAlignment.Center;
            line.Children.Add(text);
            // In a narrow window the name needs the room
            line.SizeChanged += (_, e) => drawing.Show(e.NewSize.Width >= 480);
            body = Motion.Press(new Button { Content = line, Style = (Style)Application.Current.FindResource("Tile"), HorizontalContentAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(0, 0, 0, 12) }, hover: 1.01);
            body.Click += (_, _) => links.Open(Number);
            AutomationProperties.SetName(body, L.T($"Open P{Number} {p.Pad.Name}", $"Buka P{Number} {p.Pad.Name}"));

            // The branch: down from the title, and across to this controller
            var all = new Grid();
            all.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) });
            all.ColumnDefinitions.Add(new ColumnDefinition());
            all.RowDefinitions.Add(new RowDefinition());
            all.RowDefinitions.Add(new RowDefinition());
            var down = new Border { Width = 2, Background = Theme.CardBorder, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(6, 0, 0, 0) };
            if (!last) Grid.SetRowSpan(down, 2);
            var across = new Border { Height = 2, Background = Theme.CardBorder, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(6, 0, 4, 0) };
            Grid.SetColumn(body, 1);
            Grid.SetRowSpan(body, 2);
            foreach (var e in (UIElement[])[down, across, body]) all.Children.Add(e);
            View = all;
        }

        // The colors one after the other, then back to the profile's
        static Rgb? Next(Rgb? now)
        {
            var i = Array.FindIndex(Colors, c => c.Color == now) + 1;
            return i < Colors.Length ? Colors[i].Color : null;
        }

        public void Show(PlayerStatus p, Rgb? own, ProfileKeeper profiles)
        {
            var mode = p.Mode;
            var nobody = p.Pad.Id == uint.MaxValue;
            name.Text = nobody ? L.T("Waiting for a controller", "Menunggu controller") : p.Pad.Name;
            drawing.For(nobody ? null : p.Pad);
            drawing.Show(default, p.Connected && p.Pad.HasLight && mode != OutputMode.Native ? own ?? profiles.Of(Number).Profile.Light.Color : default);
            about.Text = nobody ? L.T("You can already open its settings", "Pengaturannya sudah bisa dibuka") : !p.Connected ? L.T("Disconnected, the number is kept for a minute", "Terputus, nomornya disimpan semenit") : string.Join(" · ", new[]
            {
                p.Plays ? null : L.T($"No place: {OutputCard.Name(mode)} mode has {PadSession.Limit(mode)}", $"Tidak kebagian: mode {OutputCard.Name(mode)} cuma {PadSession.Limit(mode)}"),
                StatusText.Link(p.Pad),
                StatusText.Touchpad(p.Pad),
                p.Battery is { } b ? L.T($"Battery {b}%", $"Baterai {b}%") : null,
                p.Charging ? L.T("Charging", "Dicas") : null,
                L.T($"{OutputCard.Name(mode)} mode", $"Mode {OutputCard.Name(mode)}"),
                L.T("Profile ", "Profil ") + profiles.Of(Number).Title,
            }.OfType<string>());
            about.Foreground = p.Plays ? Theme.Muted : Theme.Warn;
            body.Opacity = p.Connected ? 1 : 0.5;
            // Press a button to see which one it is
            if (p.Pressed) body.Background = Theme.NavSelected;
            else body.ClearValue(Control.BackgroundProperty);
            dot.Fill = own is { } c ? Ui.Brush(c) : System.Windows.Media.Brushes.Transparent;
            var called = own is { } set ? Colors.FirstOrDefault(x => x.Color == set).Name ?? "" : L.T("as in the profile", "ikut profil");
            color.ToolTip = L.T($"Light color: {called}. Click for the next one.", $"Warna lampu: {called}. Klik untuk warna berikutnya.");
            color.Show(p.Connected && p.Pad.HasLight && mode != OutputMode.Native);
            shake.Show(p.Connected && mode != OutputMode.Native);
            off.Show(p.Connected && p.Pad.IsBluetooth);
        }
    }
}
