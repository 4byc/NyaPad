using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using NyaPad.Core;

namespace NyaPad.App;

/// <summary>The parts of the controls page, in the order they are shown.</summary>
enum ControlSection { General, Light, Buttons, Touchpad, Sticks, Check }

sealed class ControlPage : IPage
{
    sealed record Row(PadInput From, Border Frame, TextBlock Label, ComboBox Target);

    readonly ProfileKeeper profile;
    readonly List<Row> rows = [];
    readonly Button reset;
    readonly TextBlock noConfirm = Ui.T(L.T("No button is ✕ or ○ anymore, so menus in games may be hard to use.", "Tidak ada lagi tombol untuk ✕ atau ○, jadi menu di game mungkin sulit dipakai."), fg: Theme.Warn, top: 8);
    readonly Slider rumble = Ui.Bar(L.T("Rumble", "Getaran"), 100, 5);
    readonly TextBlock rumbleText = Ui.T("", fg: Theme.Muted);
    readonly StickPart left, right;
    readonly CheckCard check;
    readonly TouchCard touch;
    readonly TriggerCard triggers;
    readonly LightPage light;
    readonly OutputCard output;
    readonly FrameworkElement[] unused; // cards that do nothing in the original mode
    public CheckCard Check => check;
    readonly Tabs tabs;
    public ControlSection Section => (ControlSection)tabs.Current;
    public void Open(ControlSection section) => tabs.Open((int)section);
    readonly Border notUsed = Ui.Card(Ui.T(L.T("These settings don't apply in Original mode. Choose Xbox or PlayStation under Mode to use them.", "Pengaturan ini tidak berlaku di mode Asli. Pilih Xbox atau PlayStation di Mode supaya berlaku.")), Theme.WarnSoft, Theme.Warn);
    readonly TextBlock title;
    readonly Border shared, modeNote;
    readonly TextBlock sharedText = Ui.T("");
    Profile? shown;
    OutputMode shownMode;
    bool filling;

    public FrameworkElement View { get; }

    public ControlPage(ProfileKeeper profile, Action testRumble, Action back, Action<int> colorChosen)
    {
        this.profile = profile;
        foreach (var from in ButtonMap.Inputs) rows.Add(MakeRow(from));
        reset = Ui.Button(L.T("Reset all buttons", "Kembalikan semua tombol"), () => Set(p => p with { Buttons = ButtonMap.Default }));

        rumble.ValueChanged += (_, _) => Set(p => p with { Rumble = (int)Math.Round(rumble.Value) });
        left = new StickPart(L.T("Left stick", "Stik kiri"), "left", change => Set(p => p with { LeftStick = change(p.LeftStick) }));
        right = new StickPart(L.T("Right stick", "Stik kanan"), "right", change => Set(p => p with { RightStick = change(p.RightStick) }));

        output = new OutputCard(Set);
        touch = new TouchCard(Set);
        triggers = new TriggerCard(Set);
        light = new LightPage(profile, colorChosen);
        check = new CheckCard((l, r) => Set(p => p with
        {
            LeftStick = l is { } a ? p.LeftStick with { DeadZone = a } : p.LeftStick,
            RightStick = r is { } b ? p.RightStick with { DeadZone = b } : p.RightStick,
        }));

        var sticks = Ui.Card(Ui.Stack(left.View, right.View));
        var buttons = Ui.Card(Ui.Stack(
                Ui.T(L.T("Buttons", "Tombol"), 15, bold: true),
                Ui.T(L.T("Press a button on the controller to find it here.", "Tekan tombol di controller untuk mencarinya di sini."), fg: Theme.Muted, top: 2),
                Spaced(Ui.Wrap(Groups.Select(g => Ui.Stack([.. g.Select(i => rows.First(r => r.From == i).Frame)])))),
                noConfirm,
                Ui.Buttons(reset)));
        var shake = Ui.Card(Ui.Stack(
                Ui.T(L.T("Rumble", "Getaran"), 15, bold: true),
                Ui.Row(L.T("Strength", "Kekuatan"), rumble, rumbleText),
                Ui.Buttons(Ui.Button(L.T("Test rumble", "Coba getaran"), testRumble))));
        unused = [buttons, shake, touch.View, sticks, triggers.View];

        modeNote = Ui.Card(Ui.Stack(
            Ui.T("Mode", 15, bold: true),
            Ui.T(L.T("The mode is the same for all players and comes from P1's profile.", "Mode sama untuk semua pemain, ikut profil P1."), fg: Theme.Muted, top: 4)));
        shared = Ui.Card(Ui.Stack(sharedText, Ui.Buttons(Ui.Button(L.T("Make a separate profile", "Buat profil sendiri"), () => profile.MakeOwn(profile.Editing), primary: true))), Theme.AccentSoft, Theme.AccentSoft);

        tabs = new Tabs("control",
            ("Mode", new Columns(Ui.Stack(output.View, modeNote), shake)),
            (L.T("Light", "Lampu"), light.View),
            (L.T("Buttons", "Tombol"), buttons),
            (L.T("Touchpad and motion", "Touchpad dan gerak"), touch.View),
            (L.T("Sticks and triggers", "Stik dan trigger"), new Columns(sticks, triggers.View)),
            (L.T("Check", "Cek"), check.View));
        var head = Ui.Head("", back);
        title = head.Children.OfType<TextBlock>().First();
        View = Ui.Stack(head, shared, tabs.Bar, notUsed, tabs.Content);
    }

    public void Show(EngineStatus s)
    {
        var (p, mode, number) = (profile.Edited.Profile, profile.Current.Output, profile.Editing);
        var mine = profile.Edited.Id != profile.Active.Id;
        title.Text = number == 1 ? L.T("Controls", "Kontrol") : L.T($"Controls for P{number}", $"Kontrol P{number}") + (mine && profile.Edited.Title != $"P{number}" ? $" · {profile.Edited.Title}" : "");
        shared.Show(number > 1 && !mine);
        sharedText.Text = L.T($"P{number} uses the same profile as P1, so a change here is for both.", $"P{number} pakai profil yang sama dengan P1, jadi perubahan di sini berlaku untuk keduanya.");
        output.View.Show(!mine);
        modeNote.Show(mine);
        if (number > 1)
        {
            var player = s.Players.FirstOrDefault(x => x.Number == number && x.Connected);
            s = s with { Pad = player?.Pad, Battery = player?.Battery, Charging = player?.Charging ?? false };
        }
        notUsed.Show(mode == OutputMode.Native && Section is ControlSection.Buttons or ControlSection.Touchpad or ControlSection.Sticks);
        if (p != shown || mode != shownMode) Fill(p);
        foreach (var r in rows) r.Frame.Background = Pressed(s.Input, r.From) ? Theme.NavSelected : System.Windows.Media.Brushes.Transparent;
        check.Show(s);
        touch.Show(s);
        if (Section == ControlSection.Light) light.Show(s);
        left.Stick.Show(s.Input.LeftX, s.Input.LeftY, p.LeftStick);
        right.Stick.Show(s.Input.RightX, s.Input.RightY, p.RightStick);
    }

    void Fill(Profile p)
    {
        filling = true;
        foreach (var r in rows)
        {
            r.Target.SelectedIndex = p.Buttons[r.From] is { } to ? (int)to : ButtonMap.Inputs.Length;
            r.Label.Foreground = p.Buttons[r.From] == r.From ? Theme.Text : Theme.Accent;
        }
        reset.IsEnabled = !p.Buttons.Equals(ButtonMap.Default);
        reset.Opacity = reset.IsEnabled ? 1 : 0.45;
        noConfirm.Show(!ButtonMap.Inputs.Any(i => p.Buttons[i] is PadInput.Cross or PadInput.Circle));
        output.Fill(p.Output);
        foreach (var card in unused) card.Enable(profile.Current.Output != OutputMode.Native);
        rumble.Value = p.Rumble;
        rumbleText.Text = p.Rumble == 0 ? L.T("Off", "Mati") : $"{p.Rumble}%";
        touch.Fill(p);
        triggers.Fill(p.Triggers);
        left.Fill(p.LeftStick);
        right.Fill(p.RightStick);
        (shown, shownMode) = (p, profile.Current.Output);
        filling = false;
    }

    void Set(Func<Profile, Profile> change)
    {
        if (filling) return;
        profile.Change(change);
        Fill(profile.Edited.Profile);
    }

    static readonly PadInput[][] Groups =
    [
        [PadInput.Cross, PadInput.Circle, PadInput.Square, PadInput.Triangle, PadInput.Share, PadInput.Options],
        [PadInput.L1, PadInput.L2, PadInput.L3, PadInput.R1, PadInput.R2, PadInput.R3],
        [PadInput.Up, PadInput.Down, PadInput.Left, PadInput.Right, PadInput.PS, PadInput.Touchpad],
    ];

    Row MakeRow(PadInput from)
    {
        var target = Ui.Pick(Name(from), [.. ButtonMap.Inputs.Select(Name), L.T("Off", "Mati")],
            i => Set(p => p with { Buttons = p.Buttons.With(from, i < ButtonMap.Inputs.Length ? (PadInput)i : null) }));
        target.Width = 134;

        var label = Ui.T(Name(from));
        label.VerticalAlignment = VerticalAlignment.Center;
        var line = new DockPanel();
        DockPanel.SetDock(target, Dock.Right);
        line.Children.Add(target);
        line.Children.Add(label);
        return new Row(from, new Border { Width = 264, Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(0, 0, 6, 2), CornerRadius = new CornerRadius(8), Child = line }, label, target);
    }

    static FrameworkElement Spaced(FrameworkElement e)
    {
        e.Margin = new Thickness(-8, 10, -8, 0);
        return e;
    }

    static bool Pressed(in PadState s, PadInput i) => i switch
    {
        PadInput.L2 => s.LeftTrigger > 8000,
        PadInput.R2 => s.RightTrigger > 8000,
        _ => Enum.TryParse<PadButtons>(i.ToString(), out var bit) && (s.Buttons & bit) != 0,
    };

    public static string Name(PadInput i) => i switch
    {
        PadInput.Cross => "✕",
        PadInput.Circle => "○",
        PadInput.Square => "◻",
        PadInput.Triangle => "△",
        PadInput.L3 => L.T("L3 (stick click)", "L3 (klik stik)"),
        PadInput.R3 => L.T("R3 (stick click)", "R3 (klik stik)"),
        PadInput.Share => "SHARE",
        PadInput.Options => "OPTIONS",
        PadInput.Touchpad => L.T("Touchpad click", "Klik touchpad"),
        PadInput.Up => L.T("D-pad up", "D-pad atas"),
        PadInput.Down => L.T("D-pad down", "D-pad bawah"),
        PadInput.Left => L.T("D-pad left", "D-pad kiri"),
        PadInput.Right => L.T("D-pad right", "D-pad kanan"),
        _ => i.ToString(),
    };

    sealed class StickPart
    {
        static (string Name, StickCurve Curve)[] Curves =>
            [(L.T("Normal", "Normal"), StickCurve.Linear), (L.T("Smooth", "Halus"), StickCurve.Smooth), (L.T("Fast", "Cepat"), StickCurve.Fast)];

        readonly Slider deadZone = Ui.Bar(L.T("Dead zone", "Deadzone"), StickSettings.MaxDeadZone, 1);
        readonly TextBlock deadZoneText = Ui.T("", fg: Theme.Muted);
        readonly RadioButton[] curves;

        public StickView Stick { get; } = new() { Margin = new Thickness(0, 0, 18, 0), VerticalAlignment = VerticalAlignment.Center };
        public FrameworkElement View { get; }

        public StickPart(string title, string group, Action<Func<StickSettings, StickSettings>> set)
        {
            deadZone.ValueChanged += (_, _) => set(s => s with { DeadZone = (int)Math.Round(deadZone.Value) });
            curves = [.. Curves.Select(c =>
            {
                var b = Ui.Radio("Choice", group, c.Name, () => set(s => s with { Curve = c.Curve }));
                b.Content = c.Name;
                return b;
            })];
            var row = new DockPanel { Margin = new Thickness(0, 4, 0, 10) };
            DockPanel.SetDock(Stick, Dock.Left);
            row.Children.Add(Stick);
            row.Children.Add(Ui.Stack(
                Ui.T(title, 15, bold: true),
                Ui.Row(L.T("Dead zone", "Deadzone"), deadZone, deadZoneText),
                Ui.Row(L.T("Response", "Respons"), Ui.Wrap(curves))));
            View = row;
        }

        public void Fill(StickSettings s)
        {
            deadZone.Value = s.DeadZone;
            deadZoneText.Text = $"{s.DeadZone}%";
            foreach (var (button, c) in curves.Zip(Curves)) button.IsChecked = c.Curve == s.Curve;
        }
    }
}
