using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using NyaPad.Core;

namespace NyaPad.Linux;

/// <summary>A drawing of the controller that shows what is pressed.</summary>
sealed class PadView : Control
{
    const double W = 440, H = 290;
    static readonly Geometry Body = Geometry.Parse("M 96,62 C 120,52 150,58 160,62 L 280,62 C 290,58 320,52 344,62 C 388,74 404,150 412,214 C 418,262 386,282 362,258 C 344,240 334,214 316,206 L 124,206 C 106,214 96,240 78,258 C 54,282 22,262 28,214 C 36,150 52,74 96,62 Z");
    static readonly Geometry Wide = Geometry.Parse("M 92,60 C 112,50 148,56 158,62 L 282,62 C 292,56 328,50 348,60 C 392,78 414,150 418,208 C 421,254 392,276 366,252 C 346,234 338,212 312,207 C 280,200 160,200 128,207 C 102,212 94,234 74,252 C 48,276 19,254 22,208 C 26,150 48,78 92,60 Z");
    static readonly Geometry WidePad = Geometry.Parse("M 160,66 L 280,66 C 286,66 288,70 287,75 L 277,126 C 275,133 271,136 265,136 L 175,136 C 169,136 165,133 163,126 L 153,75 C 152,70 154,66 160,66 Z");
    static readonly Geometry Grips = Geometry.Parse("M 160,141 L 280,141 C 300,150 318,172 312,207 C 280,200 160,200 128,207 C 122,172 140,150 160,141 Z");
    static readonly Geometry ArrowShape = Geometry.Parse("M 89,88 L 107,88 L 107,107 L 98,116 L 89,107 Z");
    static readonly Geometry TriangleShape = Geometry.Parse("M 342,90 L 348,100 L 336,100 Z");
    static Typeface Font => new(FontFamily.Default, weight: FontWeight.SemiBold);

    readonly IPen line = new Pen(Look.P.PadLine, 1.5), symbol = Round(Look.P.Muted, 2), lit = Round(Look.P.OnAccent, 2);
    PadState state;
    bool dualSense;

    public PadView() => AutomationProperties.SetName(this, L.T("Controller drawing", "Gambar controller"));

    static Pen Round(IBrush brush, double width) => new(brush, width, lineCap: PenLineCap.Round);

    public void Show(PadState next, PadInfo? pad)
    {
        var wide = pad?.Name.StartsWith("DualSense") == true;
        if (next == state && wide == dualSense) return;
        (state, dualSense) = (next, wide);
        InvalidateVisual();
    }

    public override void Render(DrawingContext dc)
    {
        var scale = Math.Min(Bounds.Width / W, Bounds.Height / H);
        using var place = dc.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation((Bounds.Width - W * scale) / 2, (Bounds.Height - H * scale) / 2));

        Trigger(dc, 78, "L2", state.LeftTrigger);
        Trigger(dc, 306, "R2", state.RightTrigger);
        Bar(dc, new Rect(78, 42, 56, 14), "L1", PadButtons.L1);
        Bar(dc, new Rect(306, 42, 56, 14), "R1", PadButtons.R1);
        dc.DrawGeometry(Look.P.PadBody, line, dualSense ? Wide : Body);
        if (dualSense)
        {
            dc.DrawGeometry(Look.P.PadPart, null, Grips);
            dc.DrawGeometry(Look.P.PadPart, line, WidePad);
            dc.DrawRectangle(Fill(PadButtons.Share), line, new Rect(133, 70, 8, 17), 4, 4);
            dc.DrawRectangle(Fill(PadButtons.Options), line, new Rect(299, 70, 8, 17), 4, 4);
        }
        else
        {
            dc.DrawRectangle(Look.P.PadPart, line, new Rect(162, 74, 116, 58), 7, 7);
            dc.DrawRectangle(Fill(PadButtons.Share), line, new Rect(144, 76, 9, 20), 4, 4);
            dc.DrawRectangle(Fill(PadButtons.Options), line, new Rect(287, 76, 9, 20), 4, 4);
        }

        Arrow(dc, 0, PadButtons.Up);
        Arrow(dc, 90, PadButtons.Right);
        Arrow(dc, 180, PadButtons.Down);
        Arrow(dc, 270, PadButtons.Left);

        dc.DrawGeometry(null, Face(dc, new Point(342, 96), PadButtons.Triangle), TriangleShape);
        dc.DrawEllipse(null, Face(dc, new Point(368, 122), PadButtons.Circle), new Point(368, 122), 5.5, 5.5);
        var cross = Face(dc, new Point(342, 148), PadButtons.Cross);
        dc.DrawLine(cross, new Point(337.5, 143.5), new Point(346.5, 152.5));
        dc.DrawLine(cross, new Point(346.5, 143.5), new Point(337.5, 152.5));
        dc.DrawRectangle(null, Face(dc, new Point(316, 122), PadButtons.Square), new Rect(311, 117, 10, 10));

        Stick(dc, new Point(160, 176), state.LeftX, state.LeftY, PadButtons.L3);
        Stick(dc, new Point(280, 176), state.RightX, state.RightY, PadButtons.R3);
        dc.DrawEllipse(Fill(PadButtons.PS), line, new Point(220, 164), 9, 9);
    }

    bool On(PadButtons b) => (state.Buttons & b) != 0;
    IBrush Fill(PadButtons b) => On(b) ? Look.P.Accent : Look.P.PadPart;

    IPen Face(DrawingContext dc, Point at, PadButtons b)
    {
        dc.DrawEllipse(Fill(b), line, at, 13, 13);
        return On(b) ? lit : symbol;
    }

    void Arrow(DrawingContext dc, double angle, PadButtons b)
    {
        using var turned = dc.PushTransform(Matrix.CreateTranslation(-98, -122) * Matrix.CreateRotation(angle * Math.PI / 180) * Matrix.CreateTranslation(98, 122));
        dc.DrawGeometry(Fill(b), line, ArrowShape);
    }

    void Stick(DrawingContext dc, Point center, short x, short y, PadButtons click)
    {
        dc.DrawEllipse(Look.P.PadPart, line, center, 27, 27);
        dc.DrawEllipse(On(click) ? Look.P.Accent : Look.P.CardBorder, line, new Point(center.X + x / 32768.0 * 11, center.Y + y / 32768.0 * 11), 17, 17);
    }

    void Bar(DrawingContext dc, Rect r, string text, PadButtons b)
    {
        dc.DrawRectangle(Fill(b), line, r, 5, 5);
        Text(dc, text, r, On(b) ? Look.P.OnAccent : Look.P.Muted);
    }

    void Trigger(DrawingContext dc, double x, string text, short value)
    {
        var r = new Rect(x, 8, 56, 28);
        dc.DrawRectangle(Look.P.PadPart, null, r, 7, 7);
        var fill = r.Height * value / 32767.0;
        using (dc.PushClip(new RoundedRect(r, 7))) dc.DrawRectangle(Look.P.Accent, null, new Rect(r.X, r.Bottom - fill, r.Width, fill));
        dc.DrawRectangle(null, line, r, 7, 7);
        Text(dc, text, r, value > 16000 ? Look.P.OnAccent : Look.P.Muted);
    }

    static void Text(DrawingContext dc, string text, Rect r, IBrush brush)
    {
        var t = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Font, 10, brush);
        dc.DrawText(t, new Point(r.X + (r.Width - t.Width) / 2, r.Y + (r.Height - t.Height) / 2));
    }
}

/// <summary>A stick from above: its dead zone, where it is (outline), and what games get (filled).</summary>
sealed class StickView : Control
{
    (short X, short Y, StickSettings Settings) shown = (0, 0, new());

    public StickView(string name)
    {
        (Width, Height) = (130, 130);
        AutomationProperties.SetName(this, name);
    }

    public void Show(short x, short y, StickSettings s)
    {
        if ((x, y, s) == shown) return;
        shown = (x, y, s);
        InvalidateVisual();
    }

    public override void Render(DrawingContext dc)
    {
        const double R = 62;
        var center = new Point(65, 65);
        dc.DrawEllipse(Look.P.PadPart, new Pen(Look.P.PadLine, 1.5), center, R, R);
        var dead = R * shown.Settings.DeadZone / 100;
        if (dead > 0) dc.DrawEllipse(Look.P.CardBorder, null, center, dead, dead);
        dc.DrawEllipse(null, new Pen(Look.P.Muted, 1.5), At(shown.X, shown.Y), 8, 8);
        var (x, y) = ProfileMapper.Stick(shown.X, shown.Y, shown.Settings);
        dc.DrawEllipse(Look.P.Accent, null, At(x, y), 6, 6);

        Point At(double px, double py)
        {
            var far = Math.Max(1, Math.Sqrt(px * px + py * py) / 32767); // the corners are further out than the circle
            return new Point(65 + px / 32767 / far * R, 65 + py / 32767 / far * R);
        }
    }
}
