using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using NyaPad.Core;

namespace NyaPad.App;

/// <summary>What the page of a controller can open and do.</summary>
sealed record PadLinks(Action Back, Action<ControlSection> Control, Action Shake, Action<uint> Disconnect);

/// <summary>The page of one controller: what it does now, its profile, and the way to all its settings. Which one is <see cref="ProfileKeeper.Editing"/>.</summary>
sealed class PadPage : IPage
{
    readonly ProfileKeeper profile;
    readonly TextBlock title, about = Ui.T("", 13.5, Theme.Accent2);
    readonly Button shake, disconnect;
    readonly StackPanel actions = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
    ComboBox? picker;
    int?[] choices = []; // null is the same profile as player 1
    (ProfileSet, int)? filled;
    bool filling;
    uint? connected;
    readonly FrameworkElement header;
    readonly TileGrid tiles = new();
    readonly Tile controller, light, mode, buttons, sticks, triggers, touchpad;
    readonly PadView pad = new();
    readonly Picture<(Rgb, double)> lightPicture = Pictures.Light();
    readonly Picture<(PadButtons, bool)> faces = Pictures.Faces();
    readonly Picture<PadButtons> dpad = Pictures.Dpad();
    readonly Picture<(short, short, bool)> pulled = Pictures.Triggers();
    readonly Picture<(TouchPoint, TouchPoint, TouchLayout, IReadOnlyList<Point>)> touch = Pictures.Touch();
    readonly FrameworkElement bothSticks;
    double glow = 1;
    Point[] trail = [];
    (bool Faces, bool Dpad, bool Sticks, bool Touch) pressed;
    readonly StickView left = new(), right = new();
    readonly Stopwatch clock = Stopwatch.StartNew();

    public FrameworkElement View { get; }

    public PadPage(ProfileKeeper profile, PadLinks links)
    {
        this.profile = profile;
        shake = Ui.Icon("\uE877", L.T("Shake it to find it", "Getarkan untuk mencarinya"), links.Shake);
        disconnect = Ui.Icon("\uE7E8", L.T("Disconnect. Press PS to use it again.", "Putuskan. Tekan PS untuk memakainya lagi."), () =>
        {
            if (connected is { } id) links.Disconnect(id);
        });

        var head = Ui.Head("", links.Back);
        title = head.Children.OfType<TextBlock>().First();
        head.Margin = default;
        foreach (var e in (UIElement[])[shake, disconnect]) actions.Children.Add(e);
        var top = new DockPanel();
        DockPanel.SetDock(actions, Dock.Right);
        top.Children.Add(actions);
        top.Children.Add(head);
        about.Margin = new Thickness(48, 0, 0, 0);
        // In a narrow window the name needs the whole line
        top.SizeChanged += (_, e) =>
        {
            var narrow = e.NewSize.Width < 560;
            DockPanel.SetDock(actions, narrow ? Dock.Bottom : Dock.Right);
            actions.Margin = narrow ? new Thickness(36, 4, 0, 4) : default;
        };
        var all = Ui.Stack(top, about);
        all.Margin = new Thickness(0, 0, 0, 16);
        header = all;

        var pair = new StackPanel { Orientation = Orientation.Horizontal };
        left.Margin = new Thickness(0, 0, 10, 0);
        pair.Children.Add(left);
        pair.Children.Add(right);
        bothSticks = new Viewbox { Child = pair };
        Motion.Alive(lightPicture, t => glow = 0.9 + 0.16 * Math.Sin(t * 2));
        tiles.Add(controller = new Tile("Controller", new PadStage(pad), () => links.Control(ControlSection.Check), accent: true), isWide: true);
        tiles.Add(light = new Tile(L.T("Light", "Lampu"), lightPicture, () => links.Control(ControlSection.Light)));
        tiles.Add(mode = new Tile("Mode", faces, () => links.Control(ControlSection.General)));
        tiles.Add(buttons = new Tile(L.T("Buttons", "Tombol"), dpad, () => links.Control(ControlSection.Buttons)));
        tiles.Add(sticks = new Tile(L.T("Sticks", "Stik"), bothSticks, () => links.Control(ControlSection.Sticks)));
        tiles.Add(triggers = new Tile(L.T("Triggers", "Trigger"), pulled, () => links.Control(ControlSection.Sticks)));
        tiles.Add(touchpad = new Tile(L.T("Touchpad", "Touchpad"), touch, () => links.Control(ControlSection.Touchpad)));
        View = Ui.Stack(header, tiles);
    }

    public void Enter(int delayMs = 0)
    {
        Motion.Enter(header, -40, 0, delayMs);
        foreach (UIElement tile in tiles.Children) Motion.Enter(tile, 0, 70, delayMs += 70, 0.8);
    }

    void FillProfiles(int number)
    {
        if (filled is { } f && ReferenceEquals(f.Item1, profile.Set) && f.Item2 == number || picker is { IsDropDownOpen: true }) return;
        filled = (profile.Set, number);
        choices = [.. number == 1 ? (int?[])[] : [null], .. profile.Set.Items.Select(i => (int?)i.Id)];
        var names = choices.Select(c => c is { } id ? profile.Set.Find(id)!.Title : L.T("Same as P1", "Ikut P1"));
        // Player 1 has the active profile; new ones for it are made on the profiles page
        if (number > 1) names = names.Append(L.T("+ Separate profile", "+ Profil sendiri"));
        if (picker != null) actions.Children.Remove(picker);
        picker = Ui.Pick(L.T("Profile", "Profil"), names, i =>
        {
            if (filling) return;
            if (i < choices.Length) profile.Assign(number, choices[i]);
            else profile.MakeOwn(number);
        });
        (picker.Width, picker.Margin, picker.ToolTip) = (160, new Thickness(12, 0, 6, 0), L.T("Profile of this controller", "Profil controller ini"));
        picker.VerticalAlignment = VerticalAlignment.Center;
        actions.Children.Insert(0, picker);
    }

    public void Show(EngineStatus all)
    {
        var number = profile.Editing;
        var s = all.For(number);
        var native = profile.Edited.Profile.Output == OutputMode.Native;
        connected = s.Pad?.Id;
        var known = all.Players.FirstOrDefault(p => p.Number == number)?.Pad ?? s.Pad;
        title.Text = known == null ? $"P{number}" : $"P{number} · {known.Name}";
        about.Text = s.Pad is { } there
            ? string.Join(" · ", new[] { StatusText.Link(there), StatusText.Touchpad(there), s.Battery is { } b ? L.T($"Battery {b}%", $"Baterai {b}%") : null, s.Charging ? L.T("Charging", "Dicas") : null, StatusText.Idle(s) }.OfType<string>())
            : StatusText.Headline(s);
        shake.Show(s.Pad != null && !native);
        disconnect.Show(s.Pad is { IsBluetooth: true });
        FillProfiles(number);
        filling = true;
        picker!.SelectedIndex = Array.IndexOf(choices, number == 1 ? profile.Active.Id : profile.HasOwn(number) ? profile.Of(number).Id : null);
        filling = false;

        light.View.Show(known?.HasLight != false);
        touchpad.View.Show(known?.HasTouchpad ?? true);
        pad.For(known);
        ShowTiles(s, native);
    }

    void ShowTiles(EngineStatus s, bool native)
    {
        var p = profile.Edited.Profile;
        controller.Value = s.Pad != null ? L.T("Press anything to see it here", "Tekan apa saja, kelihatan di sini") : StatusText.Headline(s);
        pad.Opacity = s.Pad == null ? 0.45 : 1;
        pad.Show(s.Input, s.Pad == null ? default : s.Light);

        light.Value = native ? L.T("Set by the game", "Diatur game") : $"{LightPage.Name(p.Light.Mode)} · {p.Light.Brightness}%";
        lightPicture.Show((s.Pad != null ? s.Light : LightEffect.At(p.Light, clock.Elapsed, null, false), glow));

        var output = p.Output;
        mode.Value = OutputCard.Name(output) + " · " + L.T($"Rumble {p.Rumble}%", $"Getaran {p.Rumble}%");
        faces.Show((s.Input.Buttons & Faces, output == OutputMode.Xbox));

        var changed = ButtonMap.Inputs.Count(i => p.Buttons[i] != i);
        buttons.Value = changed == 0 ? L.T("Default", "Bawaan") : L.T($"{changed} changed", $"{changed} diubah");
        dpad.Show(s.Input.Buttons & Dpad);

        sticks.Value = $"Deadzone {p.LeftStick.DeadZone}% / {p.RightStick.DeadZone}%";
        left.Show(s.Input.LeftX, s.Input.LeftY, p.LeftStick);
        right.Show(s.Input.RightX, s.Input.RightY, p.RightStick);

        triggers.Value = $"{TriggerCard.Name(p.Triggers.Left)} / {TriggerCard.Name(p.Triggers.Right)}";
        pulled.Show((s.Input.LeftTrigger, s.Input.RightTrigger, PadView.KindOf(s.Pad) == PadKind.Xbox));

        var extras = new List<string> { TouchCard.Name(p.Touchpad.Layout) };
        if (p.Touchpad.Mouse) extras.Add(L.T("Moves the mouse", "Menggerakkan mouse"));
        if (p.Gyro.Mode != GyroMode.Off) extras.Add("Gyro");
        touchpad.Value = string.Join(" · ", extras);
        ShowTrail(s.Input.Touch);
        touch.Show((s.Input.Touch, s.Input.Second, p.Touchpad.Layout, trail));

        var now = ((s.Input.Buttons & Faces) != 0, (s.Input.Buttons & Dpad) != 0, (s.Input.Buttons & (PadButtons.L3 | PadButtons.R3)) != 0, (s.Input.Buttons & PadButtons.Touchpad) != 0);
        if (now.Item1 && !pressed.Faces) Motion.Bump(faces);
        if (now.Item2 && !pressed.Dpad) Motion.Bump(dpad);
        if (now.Item3 && !pressed.Sticks) Motion.Bump(bothSticks);
        if (now.Item4 && !pressed.Touch) Motion.Bump(touch);
        pressed = now;
    }

    const PadButtons Faces = PadButtons.Cross | PadButtons.Circle | PadButtons.Square | PadButtons.Triangle, Dpad = PadButtons.Up | PadButtons.Down | PadButtons.Left | PadButtons.Right;

    // Follows the finger, and catches up once it is lifted
    void ShowTrail(TouchPoint finger)
    {
        if (!Motion.On || (!finger.Down && trail.Length == 0)) return;
        trail = finger.Down ? [.. trail.TakeLast(9), new Point(finger.X, finger.Y)] : trail[1..];
    }
}
