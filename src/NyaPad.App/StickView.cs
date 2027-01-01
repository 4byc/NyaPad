using System.Windows;
using System.Windows.Media;
using NyaPad.Core;

namespace NyaPad.App;

/// <summary>A stick from above: its dead zone, where it is (outline), and what games get (filled).</summary>
sealed class StickView : FrameworkElement
{
    static readonly Pen Line = Frozen(Theme.PadLine), Real = Frozen(Theme.Muted);

    (short X, short Y, StickSettings Settings) shown = (0, 0, new());

    public StickView() => (Width, Height) = (84, 84);

    public void Show(short x, short y, StickSettings s)
    {
        if ((x, y, s) == shown) return;
        shown = (x, y, s);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        const double R = 40;
        var center = new Point(42, 42);
        dc.DrawEllipse(Theme.PadPart, Line, center, R, R);
        var dead = R * shown.Settings.DeadZone / 100;
        if (dead > 0) dc.DrawEllipse(Theme.CardBorder, null, center, dead, dead);
        dc.DrawEllipse(null, Real, At(shown.X, shown.Y), 5, 5);
        var (x, y) = ProfileMapper.Stick(shown.X, shown.Y, shown.Settings);
        dc.DrawEllipse(Theme.Accent, null, At(x, y), 4, 4);

        Point At(double px, double py)
        {
            var far = Math.Max(1, Math.Sqrt(px * px + py * py) / 32767); // the corners are further out than the circle
            return new Point(42 + px / 32767 / far * R, 42 + py / 32767 / far * R);
        }
    }

    static Pen Frozen(Brush brush)
    {
        var p = new Pen(brush, 1.5);
        p.Freeze();
        return p;
    }
}
