using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NyaPad.Core;

namespace NyaPad.App;

interface IPage
{
    FrameworkElement View { get; }
    void Show(EngineStatus status);

    /// <summary>The movement when the page opens.</summary>
    void Enter(int delayMs = 0) => Motion.EnterParts(View, 0, 36, delayMs);
}

/// <summary>What the home page can open.</summary>
sealed record HomeLinks(Action Restart, Action Setup, Action Disconnect, Action<ControlSection> Control, PlayerLinks Players);

sealed class HomePage : IPage
{
    readonly ContentControl nya = new() { Focusable = false, Margin = new Thickness(0, 0, 16, 0), VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock say = Ui.T("", 22, bold: true), headline = Ui.T("", 13.5, Theme.Accent2, top: 2);
    readonly Button action, disconnect;
    readonly TextBlock notice = Ui.T("");
    readonly Border noticeCard;
    readonly PlayerList players;
    readonly FrameworkElement header;
    readonly TileGrid tiles = new();
    readonly Tile controller, light, mode, buttons, sticks, touchpad;
    readonly PadView pad = new();
    readonly Picture<(Rgb, double)> lightPicture = Pictures.Light();
    readonly Picture<(PadButtons, bool)> faces = Pictures.Faces();
    readonly Picture<PadButtons> dpad = Pictures.Dpad();
    readonly Picture<(TouchPoint, TouchPoint, TouchLayout, IReadOnlyList<Point>)> touch = Pictures.Touch();
    readonly FrameworkElement bothSticks;
    double glow = 1;
    Point[] trail = [];
    (bool Faces, bool Dpad, bool Sticks, bool Touch) pressed;
    readonly StickView left = new(), right = new();
    readonly Stopwatch clock = Stopwatch.StartNew();
    readonly ProfileKeeper profile;
    readonly HomeLinks links;
    readonly Func<string?> warning;
    Action onAction = () => { };
    Mood? mood;

    public FrameworkElement View { get; }

    /// <param name="warning">What to say about the settings file, or null.</param>
    public HomePage(ProfileKeeper profile, HomeLinks links, Func<string?> warning)
    {
        (this.profile, this.links, this.warning) = (profile, links, warning);
        action = Ui.Button("", () => onAction(), primary: true);
        (action.VerticalAlignment, action.Margin) = (VerticalAlignment.Center, new Thickness(16, 0, 0, 0));

        disconnect = Ui.Button(L.T("Disconnect", "Putuskan"), links.Disconnect);
        (disconnect.VerticalAlignment, disconnect.Margin) = (VerticalAlignment.Center, new Thickness(16, 0, 0, 0));
        disconnect.ToolTip = L.T("Turns the controller off. Press PS to use it again.", "Mematikan controller. Tekan PS untuk memakainya lagi.");

        var row = new DockPanel { Margin = new Thickness(0, 0, 0, 16) };
        DockPanel.SetDock(action, Dock.Right);
        DockPanel.SetDock(disconnect, Dock.Right);
        var drift = new TranslateTransform();
        var floating = new Border { Child = nya, RenderTransform = drift };
        Motion.Alive(floating, t => drift.Y = Math.Sin(t * 2.2) * 2.5);
        DockPanel.SetDock(floating, Dock.Left);
        row.Children.Add(floating);
        row.Children.Add(action);
        row.Children.Add(disconnect);
        var text = Ui.Stack(say, headline);
        text.VerticalAlignment = VerticalAlignment.Center;
        row.Children.Add(text);
        header = row;

        noticeCard = Ui.Card(notice, Theme.WarnSoft, Theme.Warn);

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
        tiles.Add(touchpad = new Tile(L.T("Touchpad and motion", "Touchpad dan gerak"), touch, () => links.Control(ControlSection.Touchpad)), isWide: true);
        players = new PlayerList(links.Players);
        View = Ui.Stack(header, noticeCard, players.View, tiles);
    }

    public void Enter(int delayMs = 0)
    {
        Motion.Enter(header, -40, 0, delayMs);
        foreach (UIElement tile in tiles.Children) Motion.Enter(tile, 0, 70, delayMs += 70, 0.8);
    }

    public void Show(EngineStatus s)
    {
        if (NyaMood.For(s) is var nextMood && nextMood != mood)
        {
            mood = nextMood;
            nya.Content = NyaView.Face(nextMood, 64);
            Motion.Hop(nya);
        }
        say.Text = NyaMood.Say(s);
        headline.Text = s.Pad != null ? StatusText.Output(s.Output) : $"{StatusText.Headline(s)}. {StatusText.Detail(s)}";

        (string Label, Action Run)? button = s.State switch
        {
            EngineState.DriverMissing => (L.T("Open setup", "Buka setup"), links.Setup),
            EngineState.Failed => (L.T("Try again", "Coba lagi"), links.Restart),
            EngineState.Stopped => (L.T("Start", "Mulai"), links.Restart),
            _ => null,
        };
        action.Show(button != null);
        disconnect.Show(s.Players.Count < 2 && s.Pad is { IsBluetooth: true });
        players.Show(s);
        if (button is { } b) (action.Content, onAction) = b;

        var notices = new List<string>();
        if (warning() is { } text) notices.Add(text);
        if (s.Problem is { } problem) notices.Add(problem);
        if (s.Rivals.ToArray() is { Length: > 0 } rivals) notices.Add(Conflict(rivals));
        notice.Text = string.Join("\n\n", notices);
        noticeCard.Show(notices.Count > 0);

        ShowTiles(s);
    }

    void ShowTiles(EngineStatus s)
    {
        var p = profile.Current;
        controller.Value = s.Pad != null ? StatusText.Detail(s) : StatusText.Headline(s);
        pad.Opacity = s.Pad == null ? 0.45 : 1;
        pad.Show(s.Input, s.Pad == null ? default : s.Light);

        light.Value = p.Output == OutputMode.Native ? L.T("Set by the game", "Diatur game") : $"{LightPage.Name(p.Light.Mode)} · {p.Light.Brightness}%";
        lightPicture.Show((s.Pad != null ? s.Light : LightEffect.At(p.Light, clock.Elapsed, null, false), glow));

        mode.Value = OutputCard.Name(p.Output) + " · " + L.T($"Rumble {p.Rumble}%", $"Getaran {p.Rumble}%");
        faces.Show((s.Input.Buttons & (PadButtons.Cross | PadButtons.Circle | PadButtons.Square | PadButtons.Triangle), p.Output == OutputMode.Xbox));

        var changed = ButtonMap.Inputs.Count(i => p.Buttons[i] != i);
        buttons.Value = changed == 0 ? L.T("Default", "Bawaan") : L.T($"{changed} changed", $"{changed} diubah");
        dpad.Show(s.Input.Buttons & (PadButtons.Up | PadButtons.Down | PadButtons.Left | PadButtons.Right));

        sticks.Value = $"Deadzone {p.LeftStick.DeadZone}% / {p.RightStick.DeadZone}%";
        left.Show(s.Input.LeftX, s.Input.LeftY, p.LeftStick);
        right.Show(s.Input.RightX, s.Input.RightY, p.RightStick);

        var extras = new List<string> { TouchCard.Name(p.Touchpad.Layout) };
        if (p.Touchpad.Mouse) extras.Add(L.T("Moves the mouse", "Menggerakkan mouse"));
        if (p.Gyro.Mode != GyroMode.Off) extras.Add("Gyro");
        touchpad.Value = string.Join(" · ", extras);
        ShowTrail(s.Input.Touch);
        touch.Show((s.Input.Touch, s.Input.Second, p.Touchpad.Layout, trail));

        const PadButtons Faces = PadButtons.Cross | PadButtons.Circle | PadButtons.Square | PadButtons.Triangle, Dpad = PadButtons.Up | PadButtons.Down | PadButtons.Left | PadButtons.Right;
        var now = ((s.Input.Buttons & Faces) != 0, (s.Input.Buttons & Dpad) != 0, (s.Input.Buttons & (PadButtons.L3 | PadButtons.R3)) != 0, (s.Input.Buttons & PadButtons.Touchpad) != 0);
        if (now.Item1 && !pressed.Faces) Motion.Bump(faces);
        if (now.Item2 && !pressed.Dpad) Motion.Bump(dpad);
        if (now.Item3 && !pressed.Sticks) Motion.Bump(bothSticks);
        if (now.Item4 && !pressed.Touch) Motion.Bump(touch);
        pressed = now;
    }

    // Follows the finger, and catches up once it is lifted
    void ShowTrail(TouchPoint finger)
    {
        if (!Motion.On || (!finger.Down && trail.Length == 0)) return;
        trail = finger.Down ? [.. trail.TakeLast(9), new Point(finger.X, finger.Y)] : trail[1..];
    }

    public static string Conflict(params string[] programs)
    {
        var (en, id) = (string.Join(" and ", programs), string.Join(" dan ", programs));
        return L.T($"{en} may hold the controller too, so presses can count twice. Close {en} while you use NyaPad.", $"{id} bisa ikut memegang controller, jadi tombol bisa terbaca dobel. Tutup {id} selama memakai NyaPad.");
    }
}
