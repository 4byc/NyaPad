using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using NyaPad.Core;

namespace NyaPad.App;

interface IPage
{
    FrameworkElement View { get; }
    void Show(EngineStatus status);

    /// <summary>The movement when the page opens.</summary>
    void Enter() => Motion.Enter(View, 0, 16);
}

/// <summary>What the home page can open.</summary>
sealed record HomeLinks(Action Restart, Action Setup, Action Light, Action<ControlSection> Control);

sealed class HomePage : IPage
{
    readonly ContentControl nya = new() { Focusable = false, Margin = new Thickness(0, 0, 16, 0), VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock say = Ui.T("", 22, bold: true), headline = Ui.T("", 13.5, Theme.Accent2, top: 2);
    readonly Button action;
    readonly TextBlock notice = Ui.T("");
    readonly Border noticeCard;
    readonly FrameworkElement header;
    readonly TileGrid tiles = new();
    readonly Tile controller, light, mode, buttons, sticks, touchpad;
    readonly PadView pad = new();
    readonly Picture<Rgb> lightPicture = Pictures.Light();
    readonly Picture<(PadButtons, bool)> faces = Pictures.Faces();
    readonly Picture<PadButtons> dpad = Pictures.Dpad();
    readonly Picture<(TouchPoint, TouchLayout)> touch = Pictures.Touch();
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

        var row = new DockPanel { Margin = new Thickness(0, 0, 0, 16) };
        DockPanel.SetDock(nya, Dock.Left);
        DockPanel.SetDock(action, Dock.Right);
        row.Children.Add(nya);
        row.Children.Add(action);
        var text = Ui.Stack(say, headline);
        text.VerticalAlignment = VerticalAlignment.Center;
        row.Children.Add(text);
        header = row;

        noticeCard = Ui.Card(notice, Theme.WarnSoft, Theme.Warn);

        var bothSticks = new StackPanel { Orientation = Orientation.Horizontal };
        left.Margin = new Thickness(0, 0, 10, 0);
        bothSticks.Children.Add(left);
        bothSticks.Children.Add(right);
        tiles.Add(controller = new Tile("Controller", pad, () => links.Control(ControlSection.Check), accent: true), isWide: true);
        tiles.Add(light = new Tile(L.T("Light", "Lampu"), lightPicture, links.Light));
        tiles.Add(mode = new Tile("Mode", faces, () => links.Control(ControlSection.General)));
        tiles.Add(buttons = new Tile(L.T("Buttons", "Tombol"), dpad, () => links.Control(ControlSection.Buttons)));
        tiles.Add(sticks = new Tile(L.T("Sticks", "Stik"), new Viewbox { Child = bothSticks, StretchDirection = StretchDirection.DownOnly }, () => links.Control(ControlSection.Sticks)));
        tiles.Add(touchpad = new Tile(L.T("Touchpad and motion", "Touchpad dan gerak"), touch, () => links.Control(ControlSection.Touchpad)), isWide: true);
        View = Ui.Stack(header, noticeCard, tiles);
    }

    public void Enter()
    {
        Motion.Enter(header, 0, 12);
        var delay = 0;
        foreach (UIElement tile in tiles.Children) Motion.Enter(tile, 0, 22, delay += 45);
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
        if (button is { } b) (action.Content, onAction) = b;

        var notices = new List<string>();
        if (warning() is { } text) notices.Add(text);
        if (s.Problem is { } problem) notices.Add(problem);
        notices.AddRange(s.Rivals.Select(Conflict));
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
        lightPicture.Show(s.Pad != null ? s.Light : LightEffect.At(p.Light, clock.Elapsed, null, false));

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
        touch.Show((s.Input.Touch, p.Touchpad.Layout));
    }

    public static string Conflict(string program) =>
        L.T($"{program} is running and may hold the controller too, so presses can count twice. Close {program} while you use NyaPad.", $"{program} sedang jalan dan bisa ikut memegang controller, jadi tombol bisa terbaca dobel. Tutup {program} kalau kamu memakai NyaPad.");
}
