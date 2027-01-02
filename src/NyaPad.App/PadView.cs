using System.Globalization;
using System.Windows;
using System.Windows.Media;
using NyaPad.Core;

namespace NyaPad.App;

enum PadKind { DualShock, DualSense, Xbox, Other }

/// <summary>A drawing of the controller that shows what is pressed.</summary>
sealed class PadView : FrameworkElement
{
    const double W = 440, H = 290;
    static Pen Line => Theme.Pen(Theme.PadLine, 1.5);
    static Pen SymbolLine => Theme.Pen(Theme.Muted, 2);
    static Pen LitSymbol => Theme.Pen(Theme.OnAccent, 2);
    static readonly Geometry Body = Parse("M 96,62 C 120,52 150,58 160,62 L 280,62 C 290,58 320,52 344,62 C 388,74 404,150 412,214 C 418,262 386,282 362,258 C 344,240 334,214 316,206 L 124,206 C 106,214 96,240 78,258 C 54,282 22,262 28,214 C 36,150 52,74 96,62 Z");
    static readonly Geometry Wide = Parse("M 92,60 C 112,50 148,56 158,62 L 282,62 C 292,56 328,50 348,60 C 392,78 414,150 418,208 C 421,254 392,276 366,252 C 346,234 338,212 312,207 C 280,200 160,200 128,207 C 102,212 94,234 74,252 C 48,276 19,254 22,208 C 26,150 48,78 92,60 Z");
    static readonly Geometry WidePad = Parse("M 160,66 L 280,66 C 286,66 288,70 287,75 L 277,126 C 275,133 271,136 265,136 L 175,136 C 169,136 165,133 163,126 L 153,75 C 152,70 154,66 160,66 Z");
    static readonly Geometry Grips = Parse("M 160,141 L 280,141 C 300,150 318,172 312,207 C 280,200 160,200 128,207 C 122,172 140,150 160,141 Z");
    static readonly Typeface Font = new("Segoe UI Semibold");

    PadState state;
    Rgb light;
    PadKind kind;

    public PadView()
    {
        System.Windows.Automation.AutomationProperties.SetName(this, L.T("Controller drawing", "Gambar controller"));
    }

    public static PadKind KindOf(PadInfo? pad) => pad == null || pad.Name.StartsWith("DualShock") ? PadKind.DualShock : pad.Name.StartsWith("DualSense") ? PadKind.DualSense : pad.Name.Contains("Xbox") ? PadKind.Xbox : PadKind.Other;

    bool touchpad = true;

    /// <summary>The drawing for this controller; null is a DualShock 4.</summary>
    public void For(PadInfo? pad)
    {
        Kind = KindOf(pad);
        if (touchpad == (pad?.HasTouchpad ?? true)) return;
        touchpad = !touchpad;
        InvalidateVisual();
    }

    public PadKind Kind
    {
        get => kind;
        set
        {
            if (kind == value) return;
            kind = value;
            InvalidateVisual();
        }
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

        var xbox = kind == PadKind.Xbox;
        Trigger(dc, 78, xbox ? "LT" : "L2", state.LeftTrigger);
        Trigger(dc, 306, xbox ? "RT" : "R2", state.RightTrigger);
        Bar(dc, new Rect(78, 42, 56, 14), xbox ? "LB" : "L1", PadButtons.L1);
        Bar(dc, new Rect(306, 42, 56, 14), xbox ? "RB" : "R1", PadButtons.R1);
        dc.DrawGeometry(Theme.PadBody, Line, kind == PadKind.DualSense ? Wide : Body);

        var glow = light == default ? Theme.PadPart : Ui.Brush(light);
        if (kind == PadKind.DualSense)
        {
            // Dark middle, and the light along both sides of the touchpad
            dc.DrawGeometry(Theme.PadPart, null, Grips);
            var strip = new Pen(glow, 5) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            dc.DrawLine(strip, new Point(149, 74), new Point(160, 130));
            dc.DrawLine(strip, new Point(291, 74), new Point(280, 130));
            dc.DrawGeometry(Fill(PadButtons.Touchpad), Line, WidePad);
            dc.DrawRoundedRectangle(Fill(PadButtons.Share), Line, new Rect(133, 70, 8, 17), 4, 4);
            dc.DrawRoundedRectangle(Fill(PadButtons.Options), Line, new Rect(299, 70, 8, 17), 4, 4);
        }
        else if (kind is PadKind.Other or PadKind.Xbox)
        {
            if (touchpad) dc.DrawRoundedRectangle(Fill(PadButtons.Touchpad), Line, new Rect(176, 72, 88, 52), 10, 10);
            dc.DrawEllipse(Fill(PadButtons.Share), Line, new Point(touchpad ? 160 : 190, touchpad ? 86 : 112), 8, 8);
            dc.DrawEllipse(Fill(PadButtons.Options), Line, new Point(touchpad ? 280 : 250, touchpad ? 86 : 112), 8, 8);
        }
        else
        {
            // Touchpad with the light bar above it
            dc.DrawRoundedRectangle(glow, null, new Rect(166, 65, 108, 6), 3, 3);
            dc.DrawRoundedRectangle(Fill(PadButtons.Touchpad), Line, new Rect(162, 74, 116, 58), 7, 7);
            dc.DrawRoundedRectangle(Fill(PadButtons.Share), Line, new Rect(144, 76, 9, 20), 4, 4);
            dc.DrawRoundedRectangle(Fill(PadButtons.Options), Line, new Rect(287, 76, 9, 20), 4, 4);
        }

        // D-pad around (98, 122); on an Xbox controller it and the left stick are the other way around
        if (xbox) dc.PushTransform(new MatrixTransform(0.8, 0, 0, 0.8, 160 - 98 * 0.8, 174 - 122 * 0.8));
        Arrow(dc, 0, PadButtons.Up);
        Arrow(dc, 90, PadButtons.Right);
        Arrow(dc, 180, PadButtons.Down);
        Arrow(dc, 270, PadButtons.Left);
        if (xbox) dc.Pop();

        // Face buttons around (342, 122)
        if (xbox)
        {
            Letter(dc, new Point(342, 96), PadButtons.Triangle, "Y");
            Letter(dc, new Point(368, 122), PadButtons.Circle, "B");
            Letter(dc, new Point(342, 148), PadButtons.Cross, "A");
            Letter(dc, new Point(316, 122), PadButtons.Square, "X");
        }
        else
        {
            var triangle = Face(dc, new Point(342, 96), PadButtons.Triangle);
            dc.DrawGeometry(null, triangle, Parse("M 342,90 L 348,100 L 336,100 Z"));
            var circle = Face(dc, new Point(368, 122), PadButtons.Circle);
            dc.DrawEllipse(null, circle, new Point(368, 122), 5.5, 5.5);
            var cross = Face(dc, new Point(342, 148), PadButtons.Cross);
            dc.DrawLine(cross, new Point(337.5, 143.5), new Point(346.5, 152.5));
            dc.DrawLine(cross, new Point(346.5, 143.5), new Point(337.5, 152.5));
            var square = Face(dc, new Point(316, 122), PadButtons.Square);
            dc.DrawRectangle(null, square, new Rect(311, 117, 10, 10));
        }

        Stick(dc, xbox ? new Point(98, 122) : new Point(160, 176), state.LeftX, state.LeftY, PadButtons.L3);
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

    void Letter(DrawingContext dc, Point at, PadButtons b, string letter)
    {
        Face(dc, at, b);
        Text(dc, letter, new Rect(at.X - 13, at.Y - 13, 26, 26), On(b) ? Theme.OnAccent : Theme.Text);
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
}
