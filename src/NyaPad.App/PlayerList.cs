using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Shapes;
using NyaPad.Core;

namespace NyaPad.App;

/// <summary>What the list of players can do. Color is null for the color of the profile.</summary>
sealed record PlayerLinks(Action<uint, int> Number, Action<uint> Shake, Action<uint> Disconnect, Func<int, Rgb?> Color, Action<int, Rgb?> SetColor, ProfileKeeper Profiles, Action<int> Configure);

/// <summary>The connected controllers as a tree: which player each one is, and what belongs to it.</summary>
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
    string names = ""; // of the profiles, as in the lists

    public FrameworkElement View { get; }

    public PlayerList(PlayerLinks links)
    {
        this.links = links;
        View = Ui.Card(Ui.Stack(title, tree));
    }

    public void Show(EngineStatus s)
    {
        // With one controller the page already tells everything
        View.Show(s.Players.Count > 1);
        if (s.Players.Count < 2) return;
        title.Text = L.T($"{s.Players.Count} controllers", $"{s.Players.Count} controller");
        // Existing rows stay, so that a click or an open list is not lost
        var now = string.Join("\n", links.Profiles.Set.Items.Select(i => $"{i.Id} {i.Title}"));
        if (!rows.Select(r => (r.Number, r.Pad)).SequenceEqual(s.Players.Select(p => (p.Number, p.Pad.Id))) || now != names)
        {
            names = now;
            rows.Clear();
            tree.Children.Clear();
            foreach (var p in s.Players)
            {
                var row = new Row(p, [.. s.Players.Select(o => o.Number)], p == s.Players[^1], links);
                rows.Add(row);
                tree.Children.Add(row.View);
            }
        }
        foreach (var (row, p) in rows.Zip(s.Players)) row.Show(p, s.Output, links.Color(p.Number), links.Profiles);
    }

    sealed class Row
    {
        readonly TextBlock name = Ui.T("", 14, bold: true), about = Ui.T("", 12.5, Theme.Muted, top: 1);
        readonly Border body;
        readonly Button color, shake, off, settings;
        readonly ComboBox profile;
        readonly int?[] choices; // null is the same profile as player 1
        bool filling;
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
            (number.Width, number.VerticalAlignment, number.Margin) = (66, VerticalAlignment.Center, new Thickness(0, 0, 12, 0));
            number.ToolTip = L.T("Choose another number to swap with that player.", "Pilih nomor lain untuk bertukar dengan pemain itu.");

            color = Ui.Icon("", L.T("Light color", "Warna lampu"), () => links.SetColor(Number, Next(links.Color(Number))));
            color.Content = dot;
            shake = Ui.Icon("\uE877", L.T("Shake it to find it", "Getarkan untuk mencarinya"), () => links.Shake(Pad));
            off = Ui.Icon("\uE7E8", L.T("Disconnect", "Putuskan"), () => links.Disconnect(Pad));

            settings = Ui.Icon("\uE713", L.T($"Settings for P{Number}", $"Pengaturan P{Number}"), () => links.Configure(Number));
            choices = [.. Number == 1 ? (int?[])[] : [null], .. links.Profiles.Set.Items.Select(i => (int?)i.Id)];
            profile = Ui.Pick(L.T($"Profile of P{Number}", $"Profil P{Number}"), choices.Select(c => c is { } id ? links.Profiles.Set.Find(id)!.Title : L.T("Same as P1", "Ikut P1")), i =>
            {
                if (!filling) links.Profiles.Assign(Number, choices[i]);
            });
            (profile.Width, profile.VerticalAlignment, profile.Margin) = (138, VerticalAlignment.Center, new Thickness(0, 0, 6, 0));
            profile.ToolTip = L.T("Profile", "Profil");

            var line = new DockPanel();
            var actions = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var b in (Control[])[profile, color, shake, settings, off]) actions.Children.Add(b);
            DockPanel.SetDock(number, Dock.Left);
            line.Children.Add(number);
            line.Children.Add(actions);
            foreach (var t in (TextBlock[])[name, about]) (t.TextWrapping, t.TextTrimming) = (TextWrapping.NoWrap, TextTrimming.CharacterEllipsis);
            var text = Ui.Stack(name, about);
            text.VerticalAlignment = VerticalAlignment.Center;
            line.Children.Add(text);
            // In a narrow window the name would have no room next to them
            void Place(double width)
            {
                DockPanel.SetDock(actions, width < 560 ? Dock.Bottom : Dock.Right);
                profile.Width = width < 560 ? 106 : 138;
            }
            Place(0);
            line.SizeChanged += (_, e) => Place(e.NewSize.Width);
            body = new Border { Child = line, Padding = new Thickness(8, 5, 4, 5), CornerRadius = new CornerRadius(12) };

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
            AutomationProperties.SetName(View, $"P{Number} {p.Pad.Name}");
        }

        // The colors one after the other, then back to the profile's
        static Rgb? Next(Rgb? now)
        {
            var i = Array.FindIndex(Colors, c => c.Color == now) + 1;
            return i < Colors.Length ? Colors[i].Color : null;
        }

        public void Show(PlayerStatus p, OutputMode mode, Rgb? own, ProfileKeeper profiles)
        {
            filling = true;
            profile.SelectedIndex = Array.IndexOf(choices, Number == 1 ? profiles.Active.Id : profiles.HasOwn(Number) ? profiles.Of(Number).Id : null);
            filling = false;
            profile.Show(Number == 1 || mode != OutputMode.Native);
            settings.Show(Number == 1 || mode != OutputMode.Native);
            name.Text = p.Pad.Name;
            about.Text = !p.Connected ? L.T("Disconnected, the number is kept for a minute", "Terputus, nomornya disimpan semenit") : string.Join(" · ", new[]
            {
                p.Plays ? null : L.T($"No place: {OutputCard.Name(mode)} mode has {PadSession.Limit(mode)}", $"Tidak kebagian: mode {OutputCard.Name(mode)} cuma {PadSession.Limit(mode)}"),
                p.Pad.IsBluetooth ? "Bluetooth" : "USB",
                p.Battery is { } b ? L.T($"Battery {b}%", $"Baterai {b}%") : null,
                p.Charging ? L.T("Charging", "Dicas") : null,
            }.OfType<string>());
            about.Foreground = p.Plays ? Theme.Muted : Theme.Warn;
            body.Opacity = p.Connected ? 1 : 0.5;
            body.Background = p.Pressed ? Theme.NavSelected : System.Windows.Media.Brushes.Transparent; // press a button to see which one it is
            dot.Fill = own is { } c ? Ui.Brush(c) : System.Windows.Media.Brushes.Transparent;
            var called = own is { } set ? Colors.FirstOrDefault(x => x.Color == set).Name ?? "" : L.T("as in the profile", "ikut profil");
            color.ToolTip = L.T($"Light color: {called}. Click for the next one.", $"Warna lampu: {called}. Klik untuk warna berikutnya.");
            color.Show(p.Connected && p.Pad.HasLight && mode != OutputMode.Native);
            shake.Show(p.Connected && mode != OutputMode.Native);
            off.Show(p.Connected && p.Pad.IsBluetooth);
        }
    }
}
