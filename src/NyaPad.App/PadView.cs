using System.Globalization;
using System.Windows;
using System.Windows.Media;
using NyaPad.Core;

namespace NyaPad.App;

/// <summary>A drawing of the DualShock 4 that shows what is pressed.</summary>
sealed class PadView : FrameworkElement
{
    const double W = 440, H = 290;
    static readonly Pen Line = Frozen(Theme.PadLine, 1.5), SymbolLine = Frozen(Theme.Muted, 2), LitSymbol = Frozen(Theme.OnAccent, 2);
    static readonly Geometry Body = Parse("M 96,62 C 120,52 150,58 160,62 L 280,62 C 290,58 320,52 344,62 C 388,74 404,150 412,214 C 418,262 386,282 362,258 C 344,240 334,214 316,206 L 124,206 C 106,214 96,240 78,258 C 54,282 22,262 28,214 C 36,150 52,74 96,62 Z");
    static readonly Typeface Font = new("Segoe UI Semibold");

    PadState state;
    Rgb light;

    public PadView()
    {
        System.Windows.Automation.AutomationProperties.SetName(this, L.T("Controller drawing", "Gambar controller"));
    }

    public void Show(PadState next, Rgb color)
    {
        if (next == state && color == light) return;
        (state, light) = (next, color);
        InvalidateVisual();
    }

    protected override Size MeasureOverride(Size available)
    {
        var scale = Math.Min(Math.Min(available.Width / W, available.Height / H), 1.1);
        return new Size(W * scale, H * scale);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var scale = Math.Min(ActualWidth / W, ActualHeight / H);
        dc.PushTransform(new TranslateTransform((ActualWidth - W * scale) / 2, (ActualHeight - H * scale) / 2));
        dc.PushTransform(new ScaleTransform(scale, scale));

        Trigger(dc, 78, "L2", state.LeftTrigger);
        Trigger(dc, 306, "R2", state.RightTrigger);
        Bar(dc, new Rect(78, 42, 56, 14), "L1", PadButtons.L1);
        Bar(dc, new Rect(306, 42, 56, 14), "R1", PadButtons.R1);
        dc.DrawGeometry(Theme.PadBody, Line, Body);

        // Touchpad with the light bar above it
        dc.DrawRoundedRectangle(light == default ? Theme.PadPart : Ui.Brush(light), null, new Rect(166, 65, 108, 6), 3, 3);
        dc.DrawRoundedRectangle(Fill(PadButtons.Touchpad), Line, new Rect(162, 74, 116, 58), 7, 7);
        dc.DrawRoundedRectangle(Fill(PadButtons.Share), Line, new Rect(144, 76, 9, 20), 4, 4);
        dc.DrawRoundedRectangle(Fill(PadButtons.Options), Line, new Rect(287, 76, 9, 20), 4, 4);

        // D-pad around (98, 122)
        Arrow(dc, 0, PadButtons.Up);
        Arrow(dc, 90, PadButtons.Right);
        Arrow(dc, 180, PadButtons.Down);
        Arrow(dc, 270, PadButtons.Left);

        // Face buttons around (342, 122)
        var triangle = Face(dc, new Point(342, 96), PadButtons.Triangle);
        dc.DrawGeometry(null, triangle, Parse("M 342,90 L 348,100 L 336,100 Z"));
        var circle = Face(dc, new Point(368, 122), PadButtons.Circle);
        dc.DrawEllipse(null, circle, new Point(368, 122), 5.5, 5.5);
        var cross = Face(dc, new Point(342, 148), PadButtons.Cross);
        dc.DrawLine(cross, new Point(337.5, 143.5), new Point(346.5, 152.5));
        dc.DrawLine(cross, new Point(346.5, 143.5), new Point(337.5, 152.5));
        var square = Face(dc, new Point(316, 122), PadButtons.Square);
        dc.DrawRectangle(null, square, new Rect(311, 117, 10, 10));

        Stick(dc, new Point(160, 176), state.LeftX, state.LeftY, PadButtons.L3);
        Stick(dc, new Point(280, 176), state.RightX, state.RightY, PadButtons.R3);
        dc.DrawEllipse(Fill(PadButtons.PS), Line, new Point(220, 164), 9, 9);

        dc.Pop();
        dc.Pop();
    }

    bool On(PadButtons b) => (state.Buttons & b) != 0;

    Brush Fill(PadButtons b) => On(b) ? Theme.Accent : Theme.PadPart;

    Pen Face(DrawingContext dc, Point at, PadButtons b)
    {
        dc.DrawEllipse(Fill(b), Line, at, 13, 13);
        return On(b) ? LitSymbol : SymbolLine;
    }

    void Arrow(DrawingContext dc, double angle, PadButtons b)
    {
        dc.PushTransform(new RotateTransform(angle, 98, 122));
        dc.DrawGeometry(Fill(b), Line, Parse("M 89,88 L 107,88 L 107,107 L 98,116 L 89,107 Z"));
        dc.Pop();
    }

    void Stick(DrawingContext dc, Point center, short x, short y, PadButtons click)
    {
        dc.DrawEllipse(Theme.PadPart, Line, center, 27, 27);
        var at = new Point(center.X + x / 32768.0 * 11, center.Y + y / 32768.0 * 11);
        dc.DrawEllipse(On(click) ? Theme.Accent : Theme.CardBorder, Line, at, 17, 17);
    }

    void Bar(DrawingContext dc, Rect r, string text, PadButtons b)
    {
        dc.DrawRoundedRectangle(Fill(b), Line, r, 5, 5);
        Text(dc, text, r, On(b) ? Theme.OnAccent : Theme.Muted);
    }

    void Trigger(DrawingContext dc, double x, string text, short value)
    {
        var r = new Rect(x, 8, 56, 28);
        dc.DrawRoundedRectangle(Theme.PadPart, null, r, 7, 7);
        var fill = r.Height * value / 32767.0;
        dc.PushClip(new RectangleGeometry(r, 7, 7));
        dc.DrawRectangle(Theme.Accent, null, new Rect(r.X, r.Bottom - fill, r.Width, fill));
        dc.Pop();
        dc.DrawRoundedRectangle(null, Line, r, 7, 7);
        Text(dc, text, r, value > 16000 ? Theme.OnAccent : Theme.Muted);
    }

    void Text(DrawingContext dc, string text, Rect r, Brush brush)
    {
        var t = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Font, 10, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        dc.DrawText(t, new Point(r.X + (r.Width - t.Width) / 2, r.Y + (r.Height - t.Height) / 2));
    }

    static Geometry Parse(string path)
    {
        var g = Geometry.Parse(path);
        g.Freeze();
        return g;
    }

    static Pen Frozen(Brush brush, double width)
    {
        var p = new Pen(brush, width) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        p.Freeze();
        return p;
    }
}
