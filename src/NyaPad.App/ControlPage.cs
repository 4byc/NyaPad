using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using NyaPad.Core;

namespace NyaPad.App;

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
    public CheckCard Check => check;
    readonly Border advanced;
    readonly Button toggle;
    Profile? shown;
    bool filling;

    public FrameworkElement View { get; }

    public ControlPage(ProfileKeeper profile, Action testRumble)
    {
        this.profile = profile;
        foreach (var from in ButtonMap.Inputs) rows.Add(MakeRow(from));
        reset = Ui.Button(L.T("Reset all buttons", "Kembalikan semua tombol"), () => Set(p => p with { Buttons = ButtonMap.Default }));

        rumble.ValueChanged += (_, _) => Set(p => p with { Rumble = (int)Math.Round(rumble.Value) });
        left = new StickPart(L.T("Left stick", "Stik kiri"), "left", change => Set(p => p with { LeftStick = change(p.LeftStick) }));
        right = new StickPart(L.T("Right stick", "Stik kanan"), "right", change => Set(p => p with { RightStick = change(p.RightStick) }));

        check = new CheckCard((l, r) => Set(p => p with
        {
            LeftStick = l is { } a ? p.LeftStick with { DeadZone = a } : p.LeftStick,
            RightStick = r is { } b ? p.RightStick with { DeadZone = b } : p.RightStick,
        }));

        advanced = Ui.Card(Ui.Stack(left.View, right.View));
        advanced.Show(false);
        toggle = Ui.Button(ToggleText(false), () => ShowAdvanced(advanced.Visibility != Visibility.Visible));
        toggle.HorizontalAlignment = HorizontalAlignment.Left;
        toggle.Margin = new Thickness(0, 0, 0, 14);

        View = Ui.Stack(
            Ui.Title(L.T("Controls", "Kontrol")),
            Ui.Card(Ui.Stack(
                Ui.T(L.T("Buttons", "Tombol"), 15, bold: true),
                Ui.T(L.T("Press a button on the controller to find it here.", "Tekan tombol di controller untuk mencarinya di sini."), fg: Theme.Muted, top: 2),
                Spaced(Ui.Wrap(rows.Select(r => r.Frame))),
                noConfirm,
                Ui.Buttons(reset))),
            Ui.Card(Ui.Stack(
                Ui.T(L.T("Rumble", "Getaran"), 15, bold: true),
                Ui.Row(L.T("Strength", "Kekuatan"), rumble, rumbleText),
                Ui.Buttons(Ui.Button(L.T("Test rumble", "Coba getaran"), testRumble)))),
            check.View,
            toggle,
            advanced);
    }

    public void OpenAdvanced() => ShowAdvanced(true);

    void ShowAdvanced(bool open)
    {
        advanced.Show(open);
        toggle.Content = ToggleText(open);
    }

    static string ToggleText(bool open) => L.T("Advanced", "Lanjutan") + (open ? "  ▴" : "  ▾");

    public void Show(EngineStatus s)
    {
        var p = profile.Current;
        if (p != shown) Fill(p);
        foreach (var r in rows) r.Frame.Background = Pressed(s.Input, r.From) ? Theme.NavSelected : System.Windows.Media.Brushes.Transparent;
        check.Show(s);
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
        rumble.Value = p.Rumble;
        rumbleText.Text = p.Rumble == 0 ? L.T("Off", "Mati") : $"{p.Rumble}%";
        left.Fill(p.LeftStick);
        right.Fill(p.RightStick);
        shown = p;
        filling = false;
    }

    void Set(Func<Profile, Profile> change)
    {
        if (filling) return;
        profile.Change(change);
        Fill(profile.Current);
    }

    Row MakeRow(PadInput from)
    {
        var target = new ComboBox { Width = 148 };
        foreach (var to in ButtonMap.Inputs) target.Items.Add(Name(to));
        target.Items.Add(L.T("Off", "Mati"));
        AutomationProperties.SetName(target, Name(from));
        target.SelectionChanged += (_, _) =>
        {
            var i = target.SelectedIndex;
            if (i >= 0) Set(p => p with { Buttons = p.Buttons.With(from, i < ButtonMap.Inputs.Length ? (PadInput)i : null) });
        };
        // Otherwise scrolling the page over a dropdown would change a button by accident
        target.PreviewMouseWheel += (_, e) =>
        {
            if (target.IsDropDownOpen) return;
            e.Handled = true;
            (target.Parent as UIElement)?.RaiseEvent(new System.Windows.Input.MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = UIElement.MouseWheelEvent });
        };

        var label = Ui.T(Name(from));
        label.VerticalAlignment = VerticalAlignment.Center;
        var line = new DockPanel();
        DockPanel.SetDock(target, Dock.Right);
        line.Children.Add(target);
        line.Children.Add(label);
        return new Row(from, new Border { Width = 288, Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(0, 0, 8, 2), CornerRadius = new CornerRadius(8), Child = line }, label, target);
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

    static string Name(PadInput i) => i switch
    {
        PadInput.Cross => "✕",
        PadInput.Circle => "○",
        PadInput.Square => "□",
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
