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

    /// <summary>Opens the question of the first controller, for the sample pictures.</summary>
    public void AskSample() => rows[0].Pick(1);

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
                var row = new Row(p, players, p == players[^1], links);
                rows.Add(row);
                tree.Children.Add(row.View);
            }
        }
        foreach (var (row, p) in rows.Zip(players)) row.Show(p, links.Color(p.Number), links.Profiles);
    }

    static readonly PlayerStatus[] Nobody = [new(1, new PadInfo(uint.MaxValue, "", "", false), false, true)];

    sealed class Row
    {
        const int Small = 3; // from this many controllers on
        readonly TextBlock name, about = Ui.T("", 13, Theme.Muted);
        readonly BatteryView battery = new();
        readonly WrapPanel chips = new() { Margin = new Thickness(0, 4, 0, 0) };
        readonly Button body, color, shake, off;
        readonly ComboBox number;
        readonly PadView drawing = new() { VerticalAlignment = VerticalAlignment.Center };
        readonly Ellipse dot = new() { Width = 16, Height = 16, StrokeThickness = 1.5, Stroke = Theme.Muted };
        readonly bool large;
        readonly int own; // its place in the list of numbers
        readonly TextBlock asks = Ui.T("", 15, bold: true);
        readonly StackPanel question;
        readonly Button yes;
        PlayerStatus? asked; // who to swap with, while the question is open
        string chipText = "";

        public int Number { get; }
        public uint Pad { get; }
        public FrameworkElement View { get; }

        public Row(PlayerStatus p, IReadOnlyList<PlayerStatus> players, bool last, PlayerLinks links)
        {
            int[] numbers = [.. players.Select(o => o.Number)];
            (Number, Pad, large) = (p.Number, p.Pad.Id, numbers.Length < Small);
            name = Ui.T("", large ? 22 : 17, bold: true);
            number = Ui.Pick(L.T("Player number", "Nomor pemain"), numbers.Select(n => $"P{n}"), i =>
            {
                if (i >= 0) Ask(numbers[i] == Number ? null : players[i]);
            });
            own = Array.IndexOf(numbers, Number);
            (number.MinWidth, number.Width, number.VerticalAlignment, number.HorizontalAlignment) = (0, 72, VerticalAlignment.Center, HorizontalAlignment.Left);
            number.IsEnabled = numbers.Length > 1;
            number.ToolTip = number.IsEnabled ? L.T("Choose another number to swap with that player.", "Pilih nomor lain untuk bertukar dengan pemain itu.") : L.T("With two or more controllers you can swap their numbers here.", "Kalau ada dua controller atau lebih, nomornya bisa ditukar di sini.");
            ToolTipService.SetShowOnDisabled(number, true);

            color = Ui.Icon("", L.T("Light color", "Warna lampu"), () => links.SetColor(Number, Next(links.Color(Number))));
            color.Content = dot;
            shake = Ui.Icon("\uE877", "", () => links.Shake(Pad));
            off = Ui.Icon("\uE7E8", "", () => links.Disconnect(Pad));
            var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Background = System.Windows.Media.Brushes.Transparent };
            foreach (var b in (Button[])[color, shake, off])
            {
                (b.Background, b.Margin) = (Theme.Chip, new Thickness(6, 0, 0, 0));
                actions.Children.Add(b);
            }
            var more = Ui.Glyph("\uE76C", 14);
            more.Margin = new Thickness(12, 0, 0, 0);
            (name.TextWrapping, name.TextTrimming) = (TextWrapping.NoWrap, TextTrimming.CharacterEllipsis);

            // The controls lie on top of the card and not inside its button, so using one of them never presses the card
            var content = large ? Large(actions, more, numbers.Length) : Line(actions, more);
            content.Margin = new Thickness(21, 17, 21, 17);
            foreach (var e in (UIElement[])[drawing, name, about, battery, chips, more]) e.IsHitTestVisible = false; // a click here is for the card
            var card = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            body = Motion.Press(new Button { Style = (Style)Application.Current.FindResource("Tile") }, hover: 1.01, whole: card);
            body.Click += (_, _) => links.Open(Number);
            yes = Ui.Button(L.T("Swap", "Tukar"), () =>
            {
                var to = asked;
                Ask(null);
                if (to != null) links.Number(Pad, to.Number);
            }, primary: true);
            var no = Ui.Button(L.T("Cancel", "Batal"), Cancel);
            question = Ui.Stack(asks, Ui.T(L.T("Profile, mode and light stay with the number. An open game notices it right away.", "Profil, mode, dan lampu tetap ikut nomornya. Game yang sedang terbuka langsung ikut berubah."), 13, Theme.Muted), Ui.Buttons(yes, no));
            question.Margin = new Thickness(21, 0, 21, 17);
            question.Visibility = Visibility.Collapsed;
            question.PreviewKeyDown += (_, e) =>
            {
                if (e.Key != System.Windows.Input.Key.Escape) return;
                e.Handled = true;
                Cancel();
            };
            card.Children.Add(body);
            card.Children.Add(Ui.Stack(content, question));
            number.SelectedIndex = own; // after the question, which this closes

            // The branch: down from the title, and across to this controller
            var all = new Grid();
            all.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) });
            all.ColumnDefinitions.Add(new ColumnDefinition());
            all.RowDefinitions.Add(new RowDefinition());
            all.RowDefinitions.Add(new RowDefinition());
            var down = new Border { Width = 2, Background = Theme.CardBorder, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(6, 0, 0, 0) };
            if (!last) Grid.SetRowSpan(down, 2);
            var across = new Border { Height = 2, Background = Theme.CardBorder, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(6, 0, 4, 0) };
            Grid.SetColumn(card, 1);
            Grid.SetRowSpan(card, 2);
            foreach (var e in (UIElement[])[down, across, card]) all.Children.Add(e);
            View = all;
        }

        void Cancel()
        {
            Ask(null);
            number.Focus();
        }

        // Nobody changes places before the user says so. Null takes the question back
        void Ask(PlayerStatus? other)
        {
            asked = other;
            question.Show(other != null);
            if (other == null)
            {
                number.SelectedIndex = own;
                return;
            }
            asks.Text = L.T($"Swap P{Number} {name.Text} with P{other.Number} {other.Pad.Name}?", $"Tukar P{Number} {name.Text} dengan P{other.Number} {other.Pad.Name}?");
            AutomationProperties.SetName(yes, asks.Text);
            if (number.IsKeyboardFocusWithin) question.Dispatcher.BeginInvoke(() => yes.Focus(), System.Windows.Threading.DispatcherPriority.Input);
        }

        /// <summary>Picks a number as the user would, for the sample pictures.</summary>
        public void Pick(int index) => number.SelectedIndex = index;

        // One or two controllers: a big drawing that moves along, and everything else next to it
        DockPanel Large(FrameworkElement actions, FrameworkElement more, int count)
        {
            var top = new DockPanel();
            DockPanel.SetDock(actions, Dock.Right);
            top.Children.Add(number);
            top.Children.Add(actions);
            var title = new DockPanel { Margin = new Thickness(0, 10, 0, 4) };
            DockPanel.SetDock(more, Dock.Right);
            title.Children.Add(more);
            title.Children.Add(name);
            battery.Margin = new Thickness(0, 2, 0, 4);
            var words = Ui.Stack(top, title, battery, about, chips);
            words.VerticalAlignment = VerticalAlignment.Center;
            var line = new DockPanel();
            drawing.Margin = new Thickness(0, 0, 24, 0);
            line.Children.Add(drawing);
            line.Children.Add(words);
            line.SizeChanged += (_, e) => drawing.Width = Math.Min(count == 1 ? 380 : 250, e.NewSize.Width * (e.NewSize.Width < 480 ? 0.34 : 0.44));
            return line;
        }

        // More of them: one line each, so they all fit
        DockPanel Line(FrameworkElement actions, FrameworkElement more)
        {
            var line = new DockPanel();
            DockPanel.SetDock(more, Dock.Right);
            DockPanel.SetDock(actions, Dock.Right);
            number.Margin = new Thickness(0, 0, 16, 0);
            (drawing.Width, drawing.Margin) = (92, new Thickness(0, 0, 16, 0));
            foreach (var e in (UIElement[])[number, more, actions, drawing]) line.Children.Add(e);
            about.TextWrapping = TextWrapping.NoWrap;
            about.TextTrimming = TextTrimming.CharacterEllipsis;
            battery.Margin = new Thickness(0, 0, 10, 0);
            var second = new DockPanel { Margin = new Thickness(0, 2, 0, 0) };
            second.Children.Add(battery);
            second.Children.Add(about);
            var words = Ui.Stack(name, second);
            words.VerticalAlignment = VerticalAlignment.Center;
            line.Children.Add(words);
            // In a narrow window the name needs the room
            line.SizeChanged += (_, e) => drawing.Show(e.NewSize.Width >= 480);
            return line;
        }

        // The colors one after the other, then back to the profile's
        static Rgb? Next(Rgb? now)
        {
            var i = Array.FindIndex(Colors, c => c.Color == now) + 1;
            return i < Colors.Length ? Colors[i].Color : null;
        }

        void ShowChips(string[] texts)
        {
            if (string.Join("\n", texts) is var all && all == chipText) return;
            chipText = all;
            chips.Children.Clear();
            foreach (var t in texts)
                chips.Children.Add(new Border { Child = Ui.T(t, 13, Theme.Muted), Background = Theme.Chip, CornerRadius = new CornerRadius(11), Padding = new Thickness(10, 3, 10, 4), Margin = new Thickness(0, 4, 6, 0) });
        }

        public void Show(PlayerStatus p, Rgb? own, ProfileKeeper profiles)
        {
            var mode = p.Mode;
            var nobody = p.Pad.Id == uint.MaxValue;
            name.Text = nobody ? L.T("Waiting for a controller", "Menunggu controller") : p.Pad.Name;
            drawing.For(nobody ? null : p.Pad);
            drawing.Show(p.Connected ? p.Input : default, p.Connected && p.Pad.HasLight && mode != OutputMode.Native ? own ?? profiles.Of(Number).Profile.Light.Color : default);
            drawing.Opacity = p.Connected ? 1 : 0.4; // only the drawing: the words must stay readable
            battery.Show(p.Connected ? p.Battery : null, p.Charging);

            var problem = nobody ? L.T("You can already open its settings", "Pengaturannya sudah bisa dibuka")
                : !p.Connected ? L.T("Disconnected, the number is kept for a minute", "Terputus, nomornya disimpan semenit")
                : !p.Plays ? L.T($"No place: {OutputCard.Name(mode)} mode has {PadSession.Limit(mode)}", $"Tidak kebagian: mode {OutputCard.Name(mode)} cuma {PadSession.Limit(mode)}") : null;
            string[] facts = !p.Connected ? [] :
            [
                .. new[] { StatusText.Link(p.Pad), StatusText.Touchpad(p.Pad) }.OfType<string>(),
                L.T($"{OutputCard.Name(mode)} mode", $"Mode {OutputCard.Name(mode)}"),
                L.T("Profile ", "Profil ") + profiles.Of(Number).Title,
            ];
            if (large) ShowChips(facts);
            about.Text = large ? problem ?? "" : problem ?? string.Join(" · ", facts);
            about.Visibility = about.Text == "" ? Visibility.Collapsed : Visibility.Visible;
            about.Foreground = p.Plays ? Theme.Muted : Theme.Warn;

            // Press a button to see which one it is
            if (p.Pressed) body.Background = Theme.NavSelected;
            else body.ClearValue(Control.BackgroundProperty);
            dot.Fill = own is { } c ? Ui.Brush(c) : System.Windows.Media.Brushes.Transparent;

            var who = $"P{Number} {name.Text}";
            AutomationProperties.SetName(body, string.Join(", ", new[] { who, p.Connected ? BatteryView.Words(p.Battery, p.Charging) : null, problem }.Concat(facts).OfType<string>()));
            AutomationProperties.SetName(number, L.T($"Player number of {who}", $"Nomor pemain {who}"));
            var called = own is { } set ? Colors.FirstOrDefault(x => x.Color == set).Name ?? "" : L.T("as in the profile", "ikut profil");
            color.Call(L.T($"Light color of {who}: {called}. Click for the next one.", $"Warna lampu {who}: {called}. Klik untuk warna berikutnya."));
            shake.Call(L.T($"Shake {who} to find it", $"Getarkan {who} untuk mencarinya"));
            off.Call(L.T($"Disconnect {who}", $"Putuskan {who}"));
            color.Show(p.Connected && p.Pad.HasLight && mode != OutputMode.Native);
            shake.Show(p.Connected && mode != OutputMode.Native);
            off.Show(p.Connected && p.Pad.IsBluetooth);
        }
    }
}
