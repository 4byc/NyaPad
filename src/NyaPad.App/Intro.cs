using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NyaPad.Core;

namespace NyaPad.App;

/// <summary>A wavy round shape, like a flower.</summary>
static class Blob
{
    public static Geometry Shape(Point center, double radius, double turn, int waves = 9, double depth = 0.1)
    {
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            const int Steps = 144;
            for (var i = 0; i < Steps; i++)
            {
                var a = Math.PI * 2 * i / Steps;
                var r = radius * (1 + depth * Math.Cos(waves * a));
                var p = new Point(center.X + r * Math.Cos(a + turn), center.Y + r * Math.Sin(a + turn));
                if (i == 0) c.BeginFigure(p, true, true);
                else c.LineTo(p, false, true);
            }
        }
        g.Freeze();
        return g;
    }
}

/// <summary>Plays once when the window opens for the first time: the four buttons dance around Nya, then the window opens through a wavy hole. A click skips it.</summary>
sealed class Intro : Grid
{
    /// <summary>When the page below starts to show.</summary>
    public const int RevealMs = 950;
    const double Reveal = RevealMs / 1000.0, End = Reveal + 0.75, NyaSize = 112;
    static readonly PadButtons[] Symbols = [PadButtons.Triangle, PadButtons.Circle, PadButtons.Cross, PadButtons.Square];

    readonly Stopwatch clock = Stopwatch.StartNew();
    readonly FrameworkElement nya = NyaView.Face(Mood.Happy, NyaSize);
    readonly ScaleTransform nyaScale = new(0, 0);
    readonly TranslateTransform nyaMove = new();
    readonly Action done;

    public Intro(Action done)
    {
        this.done = done;
        ClipToBounds = true;
        nya.RenderTransformOrigin = new Point(0.5, 0.5);
        nya.RenderTransform = new TransformGroup { Children = { nyaScale, nyaMove } };
        (nya.HorizontalAlignment, nya.VerticalAlignment) = (HorizontalAlignment.Center, VerticalAlignment.Center);
        Children.Add(nya);
        MouseLeftButtonDown += (_, _) => Finish();
        CompositionTarget.Rendering += Frame;
    }

    void Finish()
    {
        CompositionTarget.Rendering -= Frame;
        done();
    }

    void Frame(object? sender, EventArgs e)
    {
        var t = clock.Elapsed.TotalSeconds;
        if (t >= End)
        {
            Finish();
            return;
        }
        // Nya pops up, then jumps onto the logo in the sidebar
        var leave = In(t, Reveal, 0.45);
        nyaScale.ScaleX = nyaScale.ScaleY = Pop(In(t, 0.05, 0.45)) * (1 - leave * (1 - 30 / NyaSize));
        nyaMove.X = leave * (47 - ActualWidth / 2);
        nyaMove.Y = leave * (45 - ActualHeight / 2) - Math.Sin(leave * Math.PI) * 60;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var t = clock.Elapsed.TotalSeconds;
        var center = new Point(ActualWidth / 2, ActualHeight / 2);
        var all = new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight));
        var far = Math.Sqrt(center.X * center.X + center.Y * center.Y) * 1.2;
        var (ring, hole) = (Smooth(In(t, Reveal - 0.12, 0.6)) * far, Smooth(In(t, Reveal, 0.7)) * far);

        // The dark color gives way to a lighter ring, and that to the window
        Hollow(dc, Theme.AccentSoft, all, ring > 0 ? Blob.Shape(center, ring, t * 1.4) : null);
        if (ring > 0)
        {
            dc.PushClip(Blob.Shape(center, ring, t * 1.4));
            Hollow(dc, Theme.Accent, all, hole > 0 ? Blob.Shape(center, hole, -t * 1.1) : null);
            dc.Pop();
        }

        var gone = In(t, Reveal - 0.05, 0.4);
        if (gone >= 1) return;
        for (var i = 0; i < Symbols.Length; i++)
        {
            var size = Pop(In(t, 0.28 + i * 0.07, 0.4)) * (1 - gone);
            if (size <= 0) continue;
            var angle = -Math.PI / 2 + i * Math.PI / 2 + Smooth(In(t, 0.3, 1.0)) * Math.PI * 1.5;
            var away = 128 + gone * 220;
            var p = new Point(center.X + away * Math.Cos(angle), center.Y + away * Math.Sin(angle));
            dc.PushTransform(new ScaleTransform(size, size, p.X, p.Y));
            dc.DrawGeometry(Theme.Card, null, Blob.Shape(p, 30, t * 2 + i, waves: 7));
            Pictures.Symbol(dc, Symbols[i], p, 11, Pictures.SymbolPen);
            dc.Pop();
        }
    }

    static void Hollow(DrawingContext dc, Brush brush, Geometry all, Geometry? hole)
    {
        if (hole == null) dc.DrawGeometry(brush, null, all);
        else dc.DrawGeometry(brush, null, new GeometryGroup { FillRule = FillRule.EvenOdd, Children = { all, hole } });
    }

    static double In(double t, double start, double length) => Math.Clamp((t - start) / length, 0, 1);
    static double Smooth(double x) => x * x * (3 - 2 * x);

    // Ends a little too large and comes back
    static double Pop(double x) => x <= 0 ? 0 : 1 + 2.7 * Math.Pow(x - 1, 3) + 1.7 * Math.Pow(x - 1, 2);
}

/// <summary>Opens a wavy hole in a picture of how the window looked, from where the mouse is.</summary>
sealed class Reveal : FrameworkElement
{
    const double Length = 0.75;
    readonly Stopwatch clock = Stopwatch.StartNew();
    readonly ImageSource before;
    readonly Point from;
    readonly Action done;

    public Reveal(ImageSource before, Point from, Action done)
    {
        (this.before, this.from, this.done) = (before, from, done);
        (IsHitTestVisible, ClipToBounds) = (false, true);
        CompositionTarget.Rendering += Frame;
    }

    void Frame(object? sender, EventArgs e)
    {
        InvalidateVisual();
        if (clock.Elapsed.TotalSeconds < Length) return;
        CompositionTarget.Rendering -= Frame;
        done();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var t = Math.Min(clock.Elapsed.TotalSeconds / Length, 1);
        var all = new Rect(0, 0, ActualWidth, ActualHeight);
        var size = t * t * (3 - 2 * t) * Math.Sqrt(ActualWidth * ActualWidth + ActualHeight * ActualHeight) * 1.15;
        dc.PushClip(new GeometryGroup { FillRule = FillRule.EvenOdd, Children = { new RectangleGeometry(all), Blob.Shape(from, size + 1, t * 1.5) } });
        dc.DrawImage(before, all);
        dc.Pop();
    }
}
