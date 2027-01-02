using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using NyaPad.Core;

namespace NyaPad.App;

sealed class ProfilesPage : IPage
{
    readonly ProfileKeeper profile;
    readonly Func<Task<IReadOnlyList<RunningProgram>>> programs;
    readonly Action edit;
    readonly StackPanel strip = new() { Orientation = Orientation.Horizontal }, appStrip = new() { Orientation = Orientation.Horizontal };
    readonly ScrollViewer scroll;
    readonly TextBlock nothingOpen = Ui.T(L.T("No open apps found.", "Tidak ada aplikasi yang terbuka."), fg: Theme.Muted);
    readonly List<AppTile> tiles = [];
    readonly Stopwatch clock = Stopwatch.StartNew();
    IReadOnlyList<RunningProgram> apps = [];
    TimeSpan nextLook;
    bool looking;
    readonly ContentControl editor = new() { Focusable = false };
    readonly List<Card> cards = [];
    (ProfileSet Set, int Active, string Live)? shown;
    (int Active, string Games)? edited;
    bool deleting;

    public FrameworkElement View { get; }

    /// <param name="edit">Opens the controls, which change the active profile.</param>
    /// <param name="programs">The apps that are open now.</param>
    public ProfilesPage(ProfileKeeper profile, Action edit, Func<Task<IReadOnlyList<RunningProgram>>> programs)
    {
        (this.profile, this.edit, this.programs) = (profile, edit, programs);
        scroll = Sideways(strip);
        View = Ui.Stack(
            Ui.Title(L.T("Profiles", "Profil")),
            Ui.T(L.T("Open now", "Sedang terbuka"), 15, bold: true),
            Ui.T(L.T("Click an app to give it its own light, controls and mode. They switch on by themselves whenever it opens.", "Klik aplikasinya untuk memberinya lampu, kontrol, dan mode sendiri. Semuanya aktif otomatis tiap aplikasi itu dibuka."), fg: Theme.Muted, top: 2),
            nothingOpen,
            Sideways(appStrip),
            Ui.T(L.T("Your profiles", "Profilmu"), 15, bold: true),
            scroll,
            editor);
    }

    // A row that moves sideways with the mouse wheel
    static ScrollViewer Sideways(UIElement row)
    {
        var s = new ScrollViewer { Content = row, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false, Margin = new Thickness(0, 8, 0, 12) };
        s.PreviewMouseWheel += (_, e) =>
        {
            e.Handled = true;
            s.ScrollToHorizontalOffset(s.HorizontalOffset - e.Delta);
        };
        return s;
    }

    async void Look()
    {
        if (looking || clock.Elapsed < nextLook) return;
        looking = true;
        try
        {
            apps = await programs();
            // So that the icon is there while the app is closed too
            foreach (var a in apps)
                if (a.File != null && Owner(a) is { } p) profile.AddGame(p.Id, a.Name, a.File);
        }
        finally { (looking, nextLook) = (false, clock.Elapsed + TimeSpan.FromSeconds(2)); }
    }

    ProfileEntry? Owner(RunningProgram a) => profile.Set.Items.FirstOrDefault(i => i.Has(a.Name));

    void ShowApps()
    {
        // Existing tiles stay, so that a click on one is not lost
        if (!tiles.Select(t => t.Name).SequenceEqual(apps.Select(a => a.Name)))
        {
            tiles.Clear();
            appStrip.Children.Clear();
            foreach (var a in apps)
            {
                var tile = new AppTile(a.Name, () => Choose(a.Name));
                tiles.Add(tile);
                appStrip.Children.Add(tile.View);
            }
        }
        foreach (var (tile, a) in tiles.Zip(apps)) tile.Show(a, Owner(a), profile.Active.Id);
        nothingOpen.Show(apps.Count == 0);
    }

    void Choose(string app)
    {
        if (apps.FirstOrDefault(a => a.Name == app) is not { } a) return;
        var count = profile.Set.Items.Count;
        profile.Pick(a.Name, a.Title, a.File);
        if (profile.Set.Items.Count > count) scroll.Dispatcher.BeginInvoke(scroll.ScrollToRightEnd, System.Windows.Threading.DispatcherPriority.Background);
    }

    public void Show(EngineStatus status)
    {
        Look();
        ShowApps();
        var now = (profile.Set, profile.Active.Id, Live: string.Join(" ", profile.Set.Items.Where(i => profile.IsLive(i.Id)).Select(i => i.Id)));
        if (shown is { } s && s.Active == now.Id && s.Live == now.Live && ReferenceEquals(s.Set, now.Set)) return;
        var other = shown?.Active != now.Id;
        shown = now;
        if (other) deleting = false;

        // Existing cards and the editor stay: replacing them would lose a click or the focus that is on them
        if (!cards.Select(c => c.Id).SequenceEqual(profile.Set.Items.Select(i => i.Id))) MakeCards();
        foreach (var (card, p) in cards.Zip(profile.Set.Items)) card.Show(p, p.Id == now.Id, profile.IsLive(p.Id));
        var editing = (now.Id, string.Join("|", profile.Active.Games.Select(g => g.Name)));
        if (edited != editing) editor.Content = Editor(profile.Active);
        edited = editing;
        if (other) Motion.Enter(editor, 30);
    }

    public static string Game(ProfileEntry p) => p.Games.Count() is > 1 and var n ? L.T($"{n} apps", $"{n} aplikasi") : p.Game != null ? p.Game + ".exe" : p.IsDefault ? L.T("All other apps", "Semua aplikasi lain") : L.T("No app", "Tanpa aplikasi");

    void MakeCards()
    {
        cards.Clear();
        strip.Children.Clear();
        foreach (var p in profile.Set.Items)
        {
            var card = new Card(p.Id, () => profile.Select(p.Id));
            cards.Add(card);
            strip.Children.Add(card.View);
        }
        var add = Ui.Button(L.T("+  New profile", "+  Profil baru"), () =>
        {
            profile.Add(L.T("New profile", "Profil baru"));
            scroll.Dispatcher.BeginInvoke(scroll.ScrollToRightEnd, System.Windows.Threading.DispatcherPriority.Background);
        });
        (add.Width, add.VerticalAlignment) = (150, VerticalAlignment.Stretch);
        strip.Children.Add(add);
    }

    sealed class Card
    {
        readonly TextBlock name = Ui.T("", 15, bold: true), game = Ui.T("", 12.5, Theme.Muted, top: 4), mode = Ui.T("", 12.5, Theme.Muted, top: 2), use = Ui.T("", 12.5, Theme.Accent, bold: true, top: 8);

        public int Id { get; }
        public Button View { get; }

        readonly AppIcon icon = new(30);

        public Card(int id, Action select)
        {
            Id = id;
            foreach (var t in (TextBlock[])[name, game]) (t.TextWrapping, t.TextTrimming) = (TextWrapping.NoWrap, TextTrimming.CharacterEllipsis);
            View = Ui.Button("", select);
            (icon.Margin, icon.HorizontalAlignment) = (new Thickness(0, 0, 0, 8), HorizontalAlignment.Left);
            var text = Ui.Stack(icon, name, game, mode, use);
            text.Width = 146;
            (View.Content, View.Width, View.Margin) = (text, 176, new Thickness(0, 0, 10, 0));
        }

        public void Show(ProfileEntry p, bool active, bool live)
        {
            icon.Show(Programs.Icon(p.File), live);
            (name.Text, game.Text, mode.Text) = (p.Title, Game(p), OutputCard.Name(p.Profile.Output));
            use.Text = active ? L.T("In use", "Dipakai") : live ? L.T("Open", "Terbuka") : " ";
            use.Foreground = active ? Theme.Accent : Theme.Ok;
            View.BorderBrush = active ? Theme.Accent : Theme.CardBorder;
            AutomationProperties.SetName(View, p.Title);
        }
    }

    /// <summary>An open app. The second line says which profile it has.</summary>
    sealed class AppTile
    {
        readonly AppIcon icon = new(36);
        readonly TextBlock title = Ui.T("", 14, bold: true), about = Ui.T("", 12, Theme.Muted, top: 1);

        public string Name { get; }
        public Button View { get; }

        public AppTile(string name, Action choose)
        {
            Name = name;
            foreach (var t in (TextBlock[])[title, about]) (t.TextWrapping, t.TextTrimming) = (TextWrapping.NoWrap, TextTrimming.CharacterEllipsis);
            var text = Ui.Stack(title, about);
            (text.Width, text.Margin, text.VerticalAlignment) = (132, new Thickness(12, 0, 0, 0), VerticalAlignment.Center);
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(icon);
            row.Children.Add(text);
            View = Motion.Press(Ui.Button("", choose), hover: 1.03);
            (View.Content, View.Margin, View.Padding) = (row, new Thickness(0, 0, 10, 0), new Thickness(14, 10, 12, 10));
        }

        public void Show(RunningProgram app, ProfileEntry? p, int active)
        {
            icon.Show(app.Icon, p != null);
            title.Text = app.Title;
            about.Text = p == null ? L.T("+ Make a profile", "+ Buatkan profil") : p.Id == active ? "✓ " + L.T("In use", "Dipakai") : L.T("Profile: ", "Profil: ") + p.Title;
            about.Foreground = p?.Id == active ? Theme.Accent : Theme.Muted;
            View.BorderBrush = p?.Id == active ? Theme.Accent : Theme.CardBorder;
            View.ToolTip = app.Name + ".exe";
            AutomationProperties.SetName(View, app.Title);
        }
    }

    FrameworkElement Editor(ProfileEntry p)
    {
        var change = Ui.Button(L.T("Change its settings", "Ubah pengaturannya"), edit, primary: true);
        if (p.IsDefault)
            return Ui.Card(Ui.Stack(
                Ui.T(p.Title, 15, bold: true),
                Ui.T(L.T("Used whenever no app with its own profile is open.", "Dipakai selama tidak ada aplikasi berprofil yang terbuka."), fg: Theme.Muted, top: 2),
                Ui.Buttons(change)));

        var name = new TextBox { Text = p.Name, MaxLength = 40 };
        AutomationProperties.SetName(name, L.T("Name", "Nama"));
        name.LostKeyboardFocus += (_, _) =>
        {
            profile.Rename(p.Id, name.Text);
            if (profile.Set.Find(p.Id) is { } saved) name.Text = saved.Name; // an empty name is not used
        };
        name.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) profile.Rename(p.Id, name.Text);
        };

        var body = Ui.Stack(
            Ui.T(L.T("This profile", "Profil ini"), 15, bold: true),
            Ui.Row(L.T("Name", "Nama"), name),
            Ui.Row(L.T("Apps", "Aplikasi"), Games(p)),
            Ui.T(L.T("Add as many as you like. Pick the game itself, not its launcher. If the mode changes when it opens, some games need to be reopened; do that within a minute.", "Boleh lebih dari satu. Pilih gamenya, bukan launchernya. Kalau modenya berganti saat game dibuka, sebagian game perlu dibuka ulang; lakukan dalam satu menit."), 12.5, Theme.Muted, top: 4));
        if (deleting)
            body.Children.Add(Ui.T(L.T($"Delete \"{p.Name}\"? This can't be undone.", $"Hapus \"{p.Name}\"? Ini tidak bisa dibatalkan."), fg: Theme.Warn, top: 10));
        body.Children.Add(deleting
            ? Ui.Buttons(Ui.Button(L.T("Yes, delete", "Ya, hapus"), () => profile.Delete(p.Id), primary: true), Ui.Button(L.T("Cancel", "Batal"), () => Ask(false)))
            : Ui.Buttons(change, Ui.Button(L.T("Delete profile", "Hapus profil"), () => Ask(true))));
        return Ui.Card(body);
    }

    void Ask(bool delete)
    {
        deleting = delete;
        editor.Content = Editor(profile.Active);
    }

    // Every app of the profile with a button to take it out, and a list to add one
    WrapPanel Games(ProfileEntry p)
    {
        var all = new WrapPanel();
        foreach (var g in p.Games)
        {
            var icon = new AppIcon(20);
            icon.Show(Programs.Icon(g.File), false);
            var name = Ui.T(g.Name + ".exe", 13);
            (name.Margin, name.VerticalAlignment, name.MaxWidth) = (new Thickness(8, 0, 4, 0), VerticalAlignment.Center, 230);
            (name.TextWrapping, name.TextTrimming) = (TextWrapping.NoWrap, TextTrimming.CharacterEllipsis);
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var e in (UIElement[])[icon, name, Ui.Icon("\uE711", L.T($"Remove {g.Name}", $"Lepas {g.Name}"), () => profile.RemoveGame(p.Id, g.Name))]) row.Children.Add(e);
            all.Children.Add(new Border { Child = row, Padding = new Thickness(10, 0, 2, 0), Margin = new Thickness(0, 0, 8, 6), BorderBrush = Theme.CardBorder, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14) });
        }
        var add = GamePicker(p);
        (add.MinWidth, add.Margin, add.VerticalAlignment) = (190, new Thickness(0, 0, 0, 6), VerticalAlignment.Center);
        all.Children.Add(add);
        return all;
    }

    ComboBox GamePicker(ProfileEntry p)
    {
        List<RunningProgram> offered = [];
        ComboBox box = null!;
        var filling = true;
        box = Ui.Pick(L.T("Add an app", "Tambah aplikasi"), [], i =>
        {
            if (filling || i == 0) return;
            if (i <= offered.Count) profile.AddGame(p.Id, offered[i - 1].Name, offered[i - 1].File);
            else if (Browse() is { } file) profile.AddGame(p.Id, System.IO.Path.GetFileNameWithoutExtension(file), file);
            Fill([]); // nothing was chosen, or the app was here already
        });

        void Fill(IEnumerable<RunningProgram> running)
        {
            filling = true;
            offered = [.. running.Where(r => !p.Has(r.Name))];
            box.Items.Clear();
            box.Items.Add(L.T("+ Add an app", "+ Tambah aplikasi"));
            foreach (var r in offered) box.Items.Add($"{r.Name}.exe  ({r.Title})");
            box.Items.Add(L.T("Choose a file...", "Pilih file..."));
            box.SelectedIndex = 0;
            filling = false;
        }
        Fill([]);
        box.DropDownOpened += (_, _) => Fill(apps);
        return box;
    }

    static string? Browse()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Filter = L.T("Programs (*.exe)|*.exe", "Program (*.exe)|*.exe"), Title = L.T("Choose the game", "Pilih game") };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }
}
