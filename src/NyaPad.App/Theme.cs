using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace NyaPad.App;

/// <summary>The only place with color codes. Midnight and Classic are Nyanitor's. XAML uses the same colors through DynamicResource keys.</summary>
static class Theme
{
    sealed record Palette
    {
        public bool Dark { get; init; } = true;
        public required Brush Bg, SideBg, Card, BarBg, CardBorder, Text, Muted, Accent, AccentHover, OnAccent, Accent2, NavSelected, RowHover, GhostHover, AccentSoft, AccentSoftHover, PadBody, PadPart, PadLine;
        public Brush Ok = B("#4ADE80"), Warn = B("#FFC44D"), Bad = B("#FF6B6B"), WarnSoft = B("#3A2E12"), NyaFur = B("#F3ECF8"), NyaLine = B("#2A1E38");
    }

    static readonly (string Name, Palette Colors)[] All =
    [
        ("Midnight", new Palette
        {
            Bg = B("#17121F"), SideBg = B("#1C1626"), Card = B("#221A2E"), BarBg = B("#2B2138"), CardBorder = B("#3A2D4C"),
            Text = B("#F3ECF8"), Muted = B("#B6A8C8"),
            Accent = B("#FF5FA2"), AccentHover = B("#FF7FB6"), OnAccent = B("#2A0D1C"), Accent2 = B("#7CC8FF"),
            NavSelected = B("#3B2341"), RowHover = B("#2B2138"), GhostHover = B("#30253F"),
            AccentSoft = B("#5A2247"), AccentSoftHover = B("#6A2A54"),
            PadBody = B("#2E2440"), PadPart = B("#1C1626"), PadLine = B("#85779A"),
        }),
        ("Black", Dark("#000000", "#FF5FA2", "#7CC8FF", "#2A0D1C")),
        ("Ember", Dark("#120B09", "#FFB4A2", "#F2C879", "#3A120A")),
        ("Ocean", Dark("#0B141B", "#4FD1E0", "#9DB8FF", "#04272C")),
        ("Matcha", Dark("#0F150F", "#A6D977", "#F0D078", "#16290A")),
        ("Classic", new Palette
        {
            Dark = false,
            Bg = B("#F3F4F6"), SideBg = B("#FFFFFF"), Card = B("#FFFFFF"), BarBg = B("#FFFFFF"), CardBorder = B("#DDE1E7"),
            Text = B("#1B1F24"), Muted = B("#5F6670"),
            Accent = B("#1D5BD6"), AccentHover = B("#1849B0"), OnAccent = B("#FFFFFF"), Accent2 = B("#1D5BD6"),
            NavSelected = B("#DFE8FC"), RowHover = B("#E9EDF3"), GhostHover = B("#EDF0F4"),
            AccentSoft = B("#D3E0FB"), AccentSoftHover = B("#BFD2F8"),
            PadBody = B("#E6EAF1"), PadPart = B("#FFFFFF"), PadLine = B("#757C87"),
            Ok = B("#1E9A57"), Warn = B("#946200"), Bad = B("#D13A3A"), WarnSoft = B("#FCF3DC"), NyaFur = B("#FFFFFF"),
        }),
    ];

    static Palette now = All[0].Colors;
    static readonly Dictionary<(Brush, double), Pen> pens = [];

    public static IReadOnlyList<string> Names { get; } = [.. All.Select(t => t.Name)];
    public static string Name { get; private set; } = All[0].Name;

    public static Brush Bg => now.Bg;
    public static Brush Card => now.Card;
    public static Brush BarBg => now.BarBg;
    public static Brush Chip => now.RowHover;
    public static Brush CardBorder => now.CardBorder;
    public static Brush Text => now.Text;
    public static Brush Muted => now.Muted;
    public static Brush Accent => now.Accent;
    public static Brush OnAccent => now.OnAccent;
    public static Brush Accent2 => now.Accent2;
    public static Brush NavSelected => now.NavSelected;
    public static Brush AccentSoft => now.AccentSoft;
    public static Brush AccentSoftHover => now.AccentSoftHover;
    public static Brush PadBody => now.PadBody;
    public static Brush PadPart => now.PadPart;
    public static Brush PadLine => now.PadLine;
    public static Brush Ok => now.Ok;
    public static Brush Warn => now.Warn;
    public static Brush Bad => now.Bad;
    public static Brush WarnSoft => now.WarnSoft;
    public static Brush NyaFur => now.NyaFur;
    public static Brush NyaLine => now.NyaLine;
    public static Brush NyaGlass => now.Accent2;
    public static Brush NyaCheek => now.Accent;

    /// <summary>A few colors of a theme, to show what it looks like.</summary>
    public static (Brush Back, Brush Card, Brush Accent, Brush Accent2, Brush Border) Sample(string name)
    {
        var p = All.First(t => t.Name == name).Colors;
        return (p.Bg, p.Card, p.Accent, p.Accent2, p.CardBorder);
    }

    /// <summary>A line with round ends. The same one is used again.</summary>
    public static Pen Pen(Brush brush, double width)
    {
        if (pens.TryGetValue((brush, width), out var pen)) return pen;
        pen = new Pen(brush, width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        pen.Freeze();
        return pens[(brush, width)] = pen;
    }

    /// <summary>Whatever is already drawn keeps its colors until it is made again. An unknown name gives the first theme.</summary>
    public static void Use(string name, ResourceDictionary r)
    {
        (Name, now) = All.FirstOrDefault(t => t.Name == name) is { Name: not null } found ? found : All[0];
        r["ContentBg"] = now.Bg;
        r["SideBg"] = now.SideBg;
        r["CardBg"] = now.Card;
        r["CardBorder"] = now.CardBorder;
        r["Text"] = now.Text;
        r["Muted"] = now.Muted;
        r["Accent"] = now.Accent;
        r["AccentHover"] = now.AccentHover;
        r["OnAccent"] = now.OnAccent;
        r["RowHover"] = now.RowHover;
        r["NavSelected"] = now.NavSelected;
        r["GhostHover"] = now.GhostHover;
        r["FocusRing"] = now.Accent2;
        r["InputLine"] = now.PadLine;
    }

    // The other dark themes follow from their background and accent
    static Palette Dark(string background, string accent, string accent2, string onAccent)
    {
        var (bg, strong) = (C(background), C(accent));
        var tint = Mix(strong, Colors.White, 0.5);
        var text = Mix(Colors.White, strong, 0.07);
        Brush Lift(double by) => F(Mix(bg, tint, by));
        return new Palette
        {
            Bg = F(bg), SideBg = Lift(0.06), Card = Lift(0.09), BarBg = Lift(0.14), CardBorder = Lift(0.2),
            Text = F(text), Muted = F(Mix(bg, text, 0.68)),
            Accent = F(strong), AccentHover = F(Mix(strong, Colors.White, 0.2)), OnAccent = B(onAccent), Accent2 = B(accent2),
            NavSelected = F(Mix(bg, strong, 0.26)), RowHover = Lift(0.13), GhostHover = Lift(0.16),
            AccentSoft = F(Mix(bg, strong, 0.34)), AccentSoftHover = F(Mix(bg, strong, 0.42)),
            PadBody = Lift(0.17), PadPart = Lift(0.05), PadLine = Lift(0.55),
        };
    }

    static Color Mix(Color a, Color b, double part) => Color.FromRgb((byte)(a.R + (b.R - a.R) * part), (byte)(a.G + (b.G - a.G) * part), (byte)(a.B + (b.B - a.B) * part));
    static Color C(string hex) => (Color)ColorConverter.ConvertFromString(hex);
    static SolidColorBrush B(string hex) => F(C(hex));

    static SolidColorBrush F(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }

    /// <summary>Window frame in the theme's brightness (Windows 10 20H1 and later) with round corners.</summary>
    public static void Frame(Window w)
    {
        int on = now.Dark ? 1 : 0;
        _ = DwmSetWindowAttribute(new WindowInteropHelper(w).Handle, 20, ref on, sizeof(int));
        var round = 2; // Windows 11: rounded corners also without the normal title bar
        _ = DwmSetWindowAttribute(new WindowInteropHelper(w).Handle, 33, ref round, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
}
