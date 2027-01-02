using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NyaPad.Core;

namespace NyaPad.App;

/// <summary>"Touchpad and motion" on the controls page: click areas, and moving the mouse by finger or by tilting.</summary>
sealed class TouchCard
{
    public static string Name(TouchLayout layout) => Layouts.First(l => l.Layout == layout).Name;

    static (string Name, TouchLayout Layout)[] Layouts =>
        [(L.T("Whole", "Utuh"), TouchLayout.Whole), (L.T("Left/right", "Kiri/kanan"), TouchLayout.LeftRight), (L.T("Corners", "Sudut"), TouchLayout.Corners)];
    static (string Name, GyroMode Mode)[] Gyros =>
        [(L.T("Off", "Mati"), GyroMode.Off), (L.T("While holding L2", "Saat L2 ditahan"), GyroMode.WhileL2), (L.T("Always", "Selalu"), GyroMode.Always)];

    readonly RadioButton[] layouts, gyros;
    readonly (TouchZone Zone, Border Frame, TextBlock Label, ComboBox Action)[] zones;
    readonly Grid pad = new() { MaxWidth = 480, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 6, 0, 6) };
    readonly TextBlock hint = Ui.T("", 12.5, Theme.Muted, top: 2);
    readonly CheckBox slide, tap;
    readonly Slider touchSpeed = Ui.Bar(L.T("Touchpad speed", "Kecepatan touchpad"), 100, 5), gyroSpeed = Ui.Bar(L.T("Motion speed", "Kecepatan gerak"), 100, 5);
    readonly TextBlock touchText = Ui.T("", fg: Theme.Muted), gyroText = Ui.T("", fg: Theme.Muted);
    readonly ComboBox click;
    readonly DockPanel touchRow, gyroRow, clickRow;
    readonly Border touchCard, motionCard;
    TouchpadSettings shown = new();

    public FrameworkElement View { get; }

    public TouchCard(Action<Func<Profile, Profile>> set)
    {
        void Touch(Func<TouchpadSettings, TouchpadSettings> change) => set(p => p with { Touchpad = change(p.Touchpad) });

        layouts = Choices("touch", Layouts, l => Touch(t => t with { Layout = l }));
        gyros = Choices("gyro", Gyros, m => set(p => p with { Gyro = p.Gyro with { Mode = m } }));
        zones = [.. Enum.GetValues<TouchZone>().Select(z =>
        {
            var action = Ui.Pick(ZoneName(z, TouchLayout.Corners), Enum.GetValues<TouchAction>().Select(Name), i => Touch(t => With(t, z, (TouchAction)i)));
            var label = Ui.T("", 12, Theme.Muted);
            label.Margin = new Thickness(0, 0, 0, 4);
            var frame = new Border { Child = Ui.Stack(label, action), Padding = new Thickness(12, 10, 12, 12), BorderBrush = Theme.CardBorder, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Margin = new Thickness(0, 0, 6, 6) };
            Grid.SetColumn(frame, z is TouchZone.TopRight or TouchZone.BottomRight ? 1 : 0);
            Grid.SetRow(frame, z is TouchZone.BottomLeft or TouchZone.BottomRight ? 1 : 0);
            pad.Children.Add(frame);
            return (z, frame, label, action);
        })];
        for (var i = 0; i < 2; i++)
        {
            pad.ColumnDefinitions.Add(new ColumnDefinition());
            pad.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        }

        click = Ui.Pick(L.T("Click acts as", "Klik menjadi"), [.. ButtonMap.Inputs.Select(ControlPage.Name), L.T("Off", "Mati")],
            i => set(p => p with { Buttons = p.Buttons.With(PadInput.Touchpad, i < ButtonMap.Inputs.Length ? (PadInput)i : null) }));
        (click.Width, click.HorizontalAlignment) = (170, HorizontalAlignment.Left);
        clickRow = Ui.Row(L.T("Click acts as", "Klik menjadi"), click);
        slide = Ui.Check(L.T("Use as a laptop touchpad", "Pakai seperti touchpad laptop"), on => Touch(t => t with { Mouse = on }));
        tap = Ui.Check(L.T("Tap to click", "Tap untuk klik"), on => Touch(t => t with { Tap = on }));
        slide.Margin = new Thickness(0, 10, 0, 4);
        tap.Margin = new Thickness(0, 4, 0, 4);
        (touchSpeed.Minimum, gyroSpeed.Minimum) = (1, 1);
        touchSpeed.ValueChanged += (_, _) => Touch(t => t with { Speed = (int)Math.Round(touchSpeed.Value) });
        gyroSpeed.ValueChanged += (_, _) => set(p => p with { Gyro = p.Gyro with { Speed = (int)Math.Round(gyroSpeed.Value) } });
        touchRow = Ui.Row(L.T("Speed", "Kecepatan"), touchSpeed, touchText);
        gyroRow = Ui.Row(L.T("Speed", "Kecepatan"), gyroSpeed, gyroText);

        touchCard = Ui.Card(Ui.Stack(
            Ui.T("Touchpad", 15, bold: true),
            Ui.Row(L.T("Click areas", "Area klik"), Ui.Wrap(layouts)),
            pad,
            clickRow,
            hint,
            slide,
            tap,
            touchRow));
        motionCard = Ui.Card(Ui.Stack(
            Ui.T(L.T("Motion (gyro)", "Gerak (gyro)"), 15, bold: true),
            Ui.Row(L.T("Aim mouse", "Arahkan mouse"), Ui.Wrap(gyros)),
            gyroRow,
            Ui.T(L.T("The mouse doesn't work in programs that run as administrator.", "Mouse ini tidak bekerja di program yang berjalan sebagai administrator."), 12, Theme.Muted, top: 10)));
        View = new Columns(touchCard, motionCard);
    }

    /// <summary>Only what the controller has.</summary>
    public void Has(bool touchpad, bool motion)
    {
        touchCard.Show(touchpad);
        motionCard.Show(motion);
    }

    public void Show(EngineStatus s)
    {
        // The area under the finger lights up
        var at = s.Input.Touch;
        foreach (var z in zones)
            z.Frame.Background = at.Down && TouchClick.Zone(at, shown.Layout) == z.Zone ? Theme.NavSelected : Brushes.Transparent;
    }

    public void Fill(Profile p)
    {
        var t = shown = p.Touchpad;
        foreach (var (button, l) in layouts.Zip(Layouts)) button.IsChecked = l.Layout == t.Layout;
        foreach (var (button, g) in gyros.Zip(Gyros)) button.IsChecked = g.Mode == p.Gyro.Mode;
        pad.Show(t.Layout != TouchLayout.Whole);
        clickRow.Show(t is { Layout: TouchLayout.Whole, Mouse: false });
        click.SelectedIndex = p.Buttons[PadInput.Touchpad] is { } to ? (int)to : ButtonMap.Inputs.Length;
        foreach (var z in zones)
        {
            z.Frame.Show(t.Layout == TouchLayout.Corners || z.Zone is TouchZone.TopLeft or TouchZone.TopRight);
            z.Label.Text = ZoneName(z.Zone, t.Layout);
            z.Action.SelectedIndex = (int)t[z.Zone];
        }
        hint.Text = t.Layout != TouchLayout.Whole ? L.T("Click or tap an area.", "Klik atau tap salah satu area.")
            : t.Mouse ? L.T("Two fingers: scroll, or swipe sideways for back and forward. Click with two: right click.", "Dua jari: scroll, atau geser ke samping untuk kembali/maju. Klik dua jari: klik kanan.") + (t.Tap ? L.T(" To drag: tap, then touch again and slide.", " Untuk drag: tap, lalu sentuh lagi dan geser.") : "")
            : L.T("SHARE opens the map in many PC games, like the touchpad does on PlayStation.", "SHARE membuka peta di banyak game PC, seperti touchpad di PlayStation.");
        (slide.IsChecked, tap.IsChecked) = (t.Mouse, t.Tap);
        tap.Show(t.Mouse || t.Layout != TouchLayout.Whole);
        touchRow.Show(t.Mouse);
        gyroRow.Show(p.Gyro.Mode != GyroMode.Off);
        (touchSpeed.Value, touchText.Text) = (t.Speed, $"{t.Speed}%");
        (gyroSpeed.Value, gyroText.Text) = (p.Gyro.Speed, $"{p.Gyro.Speed}%");
    }

    static RadioButton[] Choices<T>(string group, (string Name, T Value)[] items, Action<T> picked) => [.. items.Select(i =>
    {
        var b = Ui.Radio("Choice", group, i.Name, () => picked(i.Value));
        b.Content = i.Name;
        return b;
    })];

    static TouchpadSettings With(TouchpadSettings t, TouchZone zone, TouchAction action) => zone switch
    {
        TouchZone.TopLeft => t with { TopLeft = action },
        TouchZone.TopRight => t with { TopRight = action },
        TouchZone.BottomLeft => t with { BottomLeft = action },
        _ => t with { BottomRight = action },
    };

    static string ZoneName(TouchZone zone, TouchLayout layout) => (zone, layout) switch
    {
        (TouchZone.TopLeft, TouchLayout.LeftRight) => L.T("Left", "Kiri"),
        (TouchZone.TopRight, TouchLayout.LeftRight) => L.T("Right", "Kanan"),
        (TouchZone.TopLeft, _) => L.T("Top left", "Kiri atas"),
        (TouchZone.TopRight, _) => L.T("Top right", "Kanan atas"),
        (TouchZone.BottomLeft, _) => L.T("Bottom left", "Kiri bawah"),
        _ => L.T("Bottom right", "Kanan bawah"),
    };

    static string Name(TouchAction a) => a switch
    {
        TouchAction.Off => L.T("Off", "Mati"),
        TouchAction.MouseLeft => L.T("Left click", "Klik kiri"),
        TouchAction.MouseRight => L.T("Right click", "Klik kanan"),
        TouchAction.MouseMiddle => L.T("Middle click", "Klik tengah"),
        _ => ControlPage.Name((PadInput)(a - TouchAction.Cross)),
    };
}
