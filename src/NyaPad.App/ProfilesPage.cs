using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using NyaPad.Core;

namespace NyaPad.App;

/// <summary>A program that is open now. Name is the process name.</summary>
sealed record RunningProgram(string Name, string Title);

sealed class ProfilesPage : IPage
{
    readonly ProfileKeeper profile;
    readonly Func<IEnumerable<RunningProgram>> programs;
    readonly Action edit;
    readonly StackPanel strip = new() { Orientation = Orientation.Horizontal };
    readonly ScrollViewer scroll;
    readonly ContentControl editor = new() { Focusable = false };
    (ProfileSet Set, int Active)? shown;
    bool deleting;

    public FrameworkElement View { get; }

    /// <param name="edit">Opens the controls, which change the active profile.</param>
    /// <param name="programs">The programs to offer as a game.</param>
    public ProfilesPage(ProfileKeeper profile, Action edit, Func<IEnumerable<RunningProgram>> programs)
    {
        (this.profile, this.edit, this.programs) = (profile, edit, programs);
        scroll = new ScrollViewer { Content = strip, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false, Margin = new Thickness(0, 0, 0, 14) };
        scroll.PreviewMouseWheel += (_, e) =>
        {
            e.Handled = true;
            scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset - e.Delta);
        };
        View = Ui.Stack(
            Ui.Title(L.T("Profiles", "Profil")),
            Ui.T(L.T("Each profile has its own light, controls and mode. Click one to use it.", "Tiap profil punya lampu, kontrol, dan mode sendiri. Klik salah satu untuk memakainya."), fg: Theme.Muted),
            Spaced(scroll),
            editor);
    }

    public void Show(EngineStatus status)
    {
        var now = (profile.Set, profile.Active.Id);
        if (shown is { } s && s.Active == now.Id && ReferenceEquals(s.Set, now.Set)) return;
        var other = shown?.Active != now.Id;
        shown = now;
        if (other) deleting = false;

        strip.Children.Clear();
        foreach (var p in profile.Set.Items) strip.Children.Add(Card(p));
        var add = Ui.Button(L.T("+  New profile", "+  Profil baru"), () =>
        {
            profile.Add(L.T("New profile", "Profil baru"));
            scroll.Dispatcher.BeginInvoke(scroll.ScrollToRightEnd, System.Windows.Threading.DispatcherPriority.Background);
        });
        (add.Width, add.VerticalAlignment) = (150, VerticalAlignment.Stretch);
        strip.Children.Add(add);

        editor.Content = Editor(profile.Active);
        if (other) Motion.Enter(editor, 30);
    }

    Button Card(ProfileEntry p)
    {
        var active = p.Id == profile.Active.Id;
        var name = Ui.T(p.Title, 15, bold: true);
        (name.TextWrapping, name.TextTrimming) = (TextWrapping.NoWrap, TextTrimming.CharacterEllipsis);
        var game = Ui.T(p.Game != null ? p.Game + ".exe" : p.IsDefault ? L.T("All other games", "Semua game lain") : L.T("No game", "Tanpa game"), 12.5, Theme.Muted, top: 4);
        (game.TextWrapping, game.TextTrimming) = (TextWrapping.NoWrap, TextTrimming.CharacterEllipsis);
        var b = Ui.Button("", () => profile.Select(p.Id));
        var text = Ui.Stack(name, game,
            Ui.T(OutputCard.Name(p.Profile.Output), 12.5, Theme.Muted, top: 2),
            Ui.T(active ? L.T("In use", "Dipakai") : " ", 12.5, Theme.Accent, bold: true, top: 8));
        text.Width = 146;
        b.Content = text;
        (b.Width, b.Margin) = (176, new Thickness(0, 0, 10, 0));
        if (active) b.BorderBrush = Theme.Accent;
        AutomationProperties.SetName(b, p.Title);
        return b;
    }

    FrameworkElement Editor(ProfileEntry p)
    {
        var change = Ui.Button(L.T("Change its settings", "Ubah pengaturannya"), edit, primary: true);
        if (p.IsDefault)
            return Ui.Card(Ui.Stack(
                Ui.T(p.Title, 15, bold: true),
                Ui.T(L.T("Used whenever no other profile fits. Make a new profile to give a game its own settings.", "Dipakai kalau tidak ada profil lain yang cocok. Buat profil baru supaya sebuah game punya pengaturan sendiri."), fg: Theme.Muted, top: 2),
                Ui.Buttons(change)));

        var name = new TextBox { Text = p.Name, MaxLength = 40 };
        AutomationProperties.SetName(name, L.T("Name", "Nama"));
        name.LostKeyboardFocus += (_, _) => profile.Rename(p.Id, name.Text);
        name.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) profile.Rename(p.Id, name.Text);
        };

        var body = Ui.Stack(
            Ui.T(L.T("This profile", "Profil ini"), 15, bold: true),
            Ui.Row(L.T("Name", "Nama"), name),
            Ui.Row("Game", GamePicker(p)),
            Ui.T(L.T("Switches on when the game starts and off when it closes. Pick the game itself, not its launcher. If the mode changes too, some games need to be reopened.", "Aktif saat game dibuka dan kembali saat ditutup. Pilih gamenya, bukan launchernya. Kalau modenya ikut berganti, sebagian game perlu dibuka ulang."), 12.5, Theme.Muted, top: 4));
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

    ComboBox GamePicker(ProfileEntry p)
    {
        List<string?> games = [];
        ComboBox box = null!;
        var filling = true;
        box = Ui.Pick("Game", [], i =>
        {
            if (filling) return;
            if (i < games.Count) profile.SetGame(p.Id, games[i]);
            else if (Browse() is { } file) profile.SetGame(p.Id, file);
            else Fill([]);
        });

        void Fill(IEnumerable<RunningProgram> running)
        {
            filling = true;
            games = [null];
            box.Items.Clear();
            box.Items.Add(L.T("No game", "Tanpa game"));
            if (p.Game != null)
            {
                games.Add(p.Game);
                box.Items.Add(p.Game + ".exe");
            }
            foreach (var r in running.Where(r => !string.Equals(r.Name, p.Game, StringComparison.OrdinalIgnoreCase)))
            {
                games.Add(r.Name);
                box.Items.Add($"{r.Name}.exe  ({r.Title})");
            }
            box.Items.Add(L.T("Choose a file...", "Pilih file..."));
            box.SelectedIndex = p.Game == null ? 0 : 1;
            filling = false;
        }
        Fill([]);
        box.DropDownOpened += (_, _) => Fill(programs());
        return box;
    }

    static string? Browse()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Filter = L.T("Programs (*.exe)|*.exe", "Program (*.exe)|*.exe"), Title = L.T("Choose the game", "Pilih game") };
        return dialog.ShowDialog() == true ? System.IO.Path.GetFileNameWithoutExtension(dialog.FileName) : null;
    }

    static FrameworkElement Spaced(FrameworkElement e)
    {
        e.Margin = new Thickness(0, 12, 0, 14);
        return e;
    }
}
