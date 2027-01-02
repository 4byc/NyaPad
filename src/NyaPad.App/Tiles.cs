using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using NyaPad.Core;

namespace NyaPad.App;

/// <summary>A large button with a picture, a big name, and the current value.</summary>
sealed class Tile
{
    readonly TextBlock value = Ui.T("", 13, Theme.Muted);

    public Button View { get; }
    readonly string name;

    public string Value
    {
        set
        {
            if (this.value.Text == value) return;
            this.value.Text = value;
            AutomationProperties.SetName(View, $"{name}: {value}");
        }
    }

    public Tile(string name, FrameworkElement picture, Action open, bool accent = false)
    {
        this.name = name;
        (value.TextWrapping, value.TextTrimming) = (TextWrapping.NoWrap, TextTrimming.CharacterEllipsis);
        var words = Ui.Stack(Ui.T(name, accent ? 22 : 18, bold: true), value);
        words.Margin = new Thickness(0, 8, 0, 0);
        var body = new DockPanel();
        DockPanel.SetDock(words, Dock.Bottom);
        body.Children.Add(words);
        body.Children.Add(picture);
        View = Motion.Press(new Button { Content = body, Style = (Style)Application.Current.FindResource("Tile"), HorizontalContentAlignment = HorizontalAlignment.Stretch }, hover: 1.025);
        View.MouseEnter += (_, _) => Motion.Size(picture, 1.08, 320);
        View.MouseLeave += (_, _) => Motion.Size(picture, 1, 260);
        if (accent) (View.Background, View.BorderBrush, value.Foreground) = (Theme.AccentSoft, Theme.AccentSoft, Theme.Text);
        AutomationProperties.SetName(View, name);
        View.Click += (_, _) => open();
    }
}

/// <summary>Places tiles in rows of four parts; a wide tile takes two. In a narrow window there are two parts.</summary>
sealed class TileGrid : Panel
{
    const double Gap = 14, Narrow = 640;
    readonly HashSet<UIElement> wide = [];

    public void Add(Tile tile, bool isWide = false)
    {
        if (isWide) wide.Add(tile.View);
        Children.Add(tile.View);
    }

    (Rect[] Places, double Height) Layout(double width)
    {
        var parts = width < Narrow ? 2 : 4;
        var part = (width - Gap * (parts - 1)) / parts;
        var height = Math.Clamp(part * 1.05, 190, 300);
        var places = new Rect[Children.Count];
        int column = 0, row = 0;
        for (var i = 0; i < places.Length; i++)
        {
            if (Children[i].Visibility == Visibility.Collapsed) continue;
            var span = wide.Contains(Children[i]) ? 2 : 1;
            if (column + span > parts) (column, row) = (0, row + 1);
            places[i] = new Rect(column * (part + Gap), row * (height + Gap), part * span + Gap * (span - 1), height);
            column += span;
        }
        FillLastRow(places, parts, width);
        return (places, (row + 1) * (height + Gap) - Gap);
    }

    // A few tiles in the last row share all of it, so there is no hole next to them
    static void FillLastRow(Rect[] places, int parts, double width)
    {
        var bottom = places.Max(p => p.Y);
        var last = Enumerable.Range(0, places.Length).Where(i => places[i].Width > 0 && places[i].Y == bottom).ToArray();
        var room = width - Gap * (last.Length - 1);
        var used = last.Sum(i => places[i].Width);
        if (used >= room - 1) return;
        var x = 0.0;
        foreach (var i in last)
        {
            var wide = places[i].Width * room / used;
            places[i] = new Rect(x, places[i].Y, wide, places[i].Height);
            x += wide + Gap;
        }
    }

    protected override Size MeasureOverride(Size room)
    {
        var (places, height) = Layout(room.Width);
        for (var i = 0; i < places.Length; i++) Children[i].Measure(places[i].Size);
        return new Size(room.Width, height);
    }

    protected override Size ArrangeOverride(Size size)
    {
        var (places, _) = Layout(size.Width);
        for (var i = 0; i < places.Length; i++) Children[i].Arrange(places[i]);
        return size;
    }
}

/// <summary>A small live drawing for a tile. It is drawn again only when what it shows changes.</summary>
sealed class Picture<T>(double width, double height, T first, Action<DrawingContext, T> draw) : FrameworkElement
{
    T shown = first;

    public void Show(T next)
    {
        if (EqualityComparer<T>.Default.Equals(next, shown)) return;
        shown = next;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var scale = Math.Min(ActualWidth / width, ActualHeight / height);
        if (scale <= 0) return;
        dc.PushTransform(new TranslateTransform((ActualWidth - width * scale) / 2, (ActualHeight - height * scale) / 2));
        dc.PushTransform(new ScaleTransform(scale, scale));
        draw(dc, shown);
        dc.Pop();
        dc.Pop();
    }
}

static class Pictures
{
    public static Pen SymbolPen => Theme.Pen(Theme.Text, 2.5);
    static Pen Line => Theme.Pen(Theme.PadLine, 1.5);
    static Pen Lit => Theme.Pen(Theme.OnAccent, 2.5);
    static readonly Geometry Arrow = Geometry.Parse("M 42,6 L 68,6 L 68,36 L 55,50 L 42,36 Z");
    static readonly Typeface Font = new("Segoe UI Semibold");

    /// <summary>The light bar with its glow, which may swell.</summary>
    public static Picture<(Rgb Color, double Glow)> Light() => new(140, 90, (default, 1), (dc, s) =>
    {
        var c = s.Color;
        var glow = new RadialGradientBrush(System.Windows.Media.Color.FromArgb(150, c.R, c.G, c.B), System.Windows.Media.Color.FromArgb(0, c.R, c.G, c.B));
        dc.DrawEllipse(glow, null, new Point(70, 45), 70 * s.Glow, 45 * s.Glow);
        dc.DrawRoundedRectangle(c == default ? Theme.PadPart : Ui.Brush(c), Line, new Rect(20, 38, 100, 14), 7, 7);
    });

    /// <summary>The four main buttons, lit while pressed. With Xbox names in Xbox mode.</summary>
    public static Picture<(PadButtons Pressed, bool Xbox)> Faces() => new(110, 110, default, (dc, s) =>
    {
        Face(55, 20, PadButtons.Triangle, "Y");
        Face(90, 55, PadButtons.Circle, "B");
        Face(55, 90, PadButtons.Cross, "A");
        Face(20, 55, PadButtons.Square, "X");

        void Face(double x, double y, PadButtons b, string letter)
        {
            var on = (s.Pressed & b) != 0;
            dc.DrawEllipse(on ? Theme.Accent : Theme.PadPart, Line, new Point(x, y), 17, 17);
            var pen = on ? Lit : SymbolPen;
            if (s.Xbox)
            {
                var text = new FormattedText(letter, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Font, 17, pen.Brush, 1.25);
                dc.DrawText(text, new Point(x - text.Width / 2, y - text.Height / 2));
                return;
            }
            Symbol(dc, b, new Point(x, y), 7, pen);
        }
    });

    /// <summary>The sign on one of the four main buttons.</summary>
    public static void Symbol(DrawingContext dc, PadButtons b, Point p, double r, Pen pen)
    {
        var s = r * 0.86;
        switch (b)
        {
            case PadButtons.Cross:
                dc.DrawLine(pen, p + new Vector(-s, -s), p + new Vector(s, s));
                dc.DrawLine(pen, p + new Vector(s, -s), p + new Vector(-s, s));
                break;
            case PadButtons.Circle: dc.DrawEllipse(null, pen, p, r, r); break;
            case PadButtons.Square: dc.DrawRectangle(null, pen, new Rect(p.X - s, p.Y - s, 2 * s, 2 * s)); break;
            default:
                Point top = p + new Vector(0, -r * 1.14), right = p + new Vector(r * 1.07, r * 0.71), left = p + new Vector(-r * 1.07, r * 0.71);
                dc.DrawLine(pen, top, right);
                dc.DrawLine(pen, right, left);
                dc.DrawLine(pen, left, top);
                break;
        }
    }

    public static Picture<PadButtons> Dpad() => new(110, 110, default, (dc, pressed) =>
    {
        Arm(0, PadButtons.Up);
        Arm(90, PadButtons.Right);
        Arm(180, PadButtons.Down);
        Arm(270, PadButtons.Left);

        void Arm(double angle, PadButtons b)
        {
            dc.PushTransform(new RotateTransform(angle, 55, 55));
            dc.DrawGeometry((pressed & b) != 0 ? Theme.Accent : Theme.PadPart, Line, Arrow);
            dc.Pop();
        }
    });

    /// <summary>Both triggers, filled as far as they are pulled.</summary>
    public static Picture<(short Left, short Right, bool Xbox)> Triggers() => new(130, 110, default, (dc, s) =>
    {
        One(14, s.Left, s.Xbox ? "LT" : "L2");
        One(74, s.Right, s.Xbox ? "RT" : "R2");

        void One(double x, short value, string name)
        {
            var r = new Rect(x, 8, 42, 94);
            dc.PushClip(new RectangleGeometry(r, 14, 14));
            dc.DrawRectangle(Theme.PadPart, null, r);
            var fill = r.Height * Math.Max(value, (short)0) / 32767.0;
            dc.DrawRectangle(Theme.Accent, null, new Rect(r.X, r.Y, r.Width, fill));
            dc.Pop();
            dc.DrawRoundedRectangle(null, Line, r, 14, 14);
            var text = new FormattedText(name, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Font, 14, value > 16000 ? Theme.OnAccent : Theme.Text, 1.25);
            dc.DrawText(text, new Point(r.X + (r.Width - text.Width) / 2, r.Y + (r.Height - text.Height) / 2));
        }
    });

    /// <summary>The touchpad with its click areas, and the finger with its trail. The last point is the newest.</summary>
    public static Picture<(TouchPoint Finger, TouchPoint Second, TouchLayout Layout, IReadOnlyList<Point> Trail)> Touch() => new(232, 116, (default, default, default, []), (dc, s) =>
    {
        var pad = new Rect(2, 2, 228, 112);
        dc.DrawRoundedRectangle(Theme.PadPart, Line, pad, 16, 16);
        if (s.Finger.Down && s.Layout != TouchLayout.Whole)
        {
            var zone = TouchClick.Zone(s.Finger, s.Layout);
            var half = s.Layout == TouchLayout.Corners;
            dc.PushClip(new RectangleGeometry(pad, 16, 16));
            dc.DrawRectangle(Theme.NavSelected, null, new Rect(zone is TouchZone.TopRight or TouchZone.BottomRight ? 116 : 2, zone is TouchZone.BottomLeft or TouchZone.BottomRight ? 58 : 2, 114, half ? 56 : 112));
            dc.Pop();
        }
        if (s.Layout != TouchLayout.Whole) dc.DrawLine(Line, new Point(116, 2), new Point(116, 114));
        if (s.Layout == TouchLayout.Corners) dc.DrawLine(Line, new Point(2, 58), new Point(230, 58));
        for (var i = 0; i < s.Trail.Count; i++)
        {
            var fresh = (i + 1.0) / (s.Trail.Count + 1);
            dc.PushOpacity(fresh * 0.5);
            dc.DrawEllipse(Theme.Accent, null, new Point(2 + s.Trail[i].X * 228, 2 + s.Trail[i].Y * 112), 7 * fresh, 7 * fresh);
            dc.Pop();
        }
        if (s.Finger.Down) dc.DrawEllipse(Theme.Accent, null, new Point(2 + s.Finger.X * 228, 2 + s.Finger.Y * 112), 8, 8);
        if (s.Second.Down) dc.DrawEllipse(Theme.Accent, null, new Point(2 + s.Second.X * 228, 2 + s.Second.Y * 112), 8, 8);
    });
}

/// <summary>The controller drawing floating over a slowly turning shape.</summary>
sealed class PadStage : Grid
{
    readonly RotateTransform turn = new();
    readonly TranslateTransform drift = new();

    public PadStage(PadView pad)
    {
        var shape = new System.Windows.Shapes.Path { Data = Blob.Shape(new Point(100, 100), 90, 0), Fill = Theme.AccentSoftHover, Stretch = Stretch.Uniform, RenderTransform = turn, RenderTransformOrigin = new Point(0.5, 0.5) };
        Children.Add(shape);
        Children.Add(new Border { Child = pad, RenderTransform = drift });
        Motion.Alive(this, t =>
        {
            turn.Angle = t * 9 % 360;
            drift.Y = Math.Sin(t * 1.5) * 3;
        });
    }
}
