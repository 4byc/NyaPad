using Avalonia.Media;
using Avalonia.Media.Immutable;


namespace NyaPad.Linux;

/// <summary>The same six themes as on Windows. The only place with color codes.</summary>
static class Look
{
    public sealed record Palette
    {
        public bool Dark { get; init; } = true;
        public required IBrush Bg, SideBg, Card, BarBg, CardBorder, Text, Muted,
            Accent, AccentHover, OnAccent, Accent2, NavSelected, RowHover, GhostHover,
            WarnSoft, PadBody, PadPart, PadLine;
        public IBrush Ok = B(OkColor), Warn = B(WarnColor), Bad = B(BadColor);
        // Janitor Nya: fur and outline. Her glasses and cheeks use the accents.
        public IBrush NyaFur = B("#F3ECF8"), NyaLine = B("#2A1E38");
        public IBrush NyaGlass => Accent2;
        public IBrush NyaCheek => Accent;
    }

    const string OkColor = "#4ADE80", WarnColor = "#FFC44D", BadColor = "#FF6B6B";

    static readonly Dictionary<string, Palette> All = new()
    {
        ["Midnight"] = new()
        {
            Bg = B("#17121F"), SideBg = B("#1C1626"), Card = B("#221A2E"), BarBg = B("#2B2138"), CardBorder = B("#3A2D4C"),
            Text = B("#F3ECF8"), Muted = B("#B6A8C8"),
            Accent = B("#FF5FA2"), AccentHover = B("#FF7FB6"), OnAccent = B("#2A0D1C"), Accent2 = B("#7CC8FF"),
            NavSelected = B("#3B2341"), RowHover = B("#2B2138"), GhostHover = B("#30253F"),
            WarnSoft = B("#3A2E12"), PadBody = B("#2E2440"), PadPart = B("#1C1626"), PadLine = B("#85779A"),
        },
        ["Black"] = MakeDark("#000000", "#FF5FA2", "#7CC8FF", "#2A0D1C"),
        ["Ember"] = MakeDark("#120B09", "#FFB4A2", "#F2C879", "#3A120A"),
        ["Ocean"] = MakeDark("#0B141B", "#4FD1E0", "#9DB8FF", "#04272C"),
        ["Matcha"] = MakeDark("#0F150F", "#A6D977", "#F0D078", "#16290A"),
        ["Classic"] = new()
        {
            Dark = false,
            Bg = B("#F3F4F6"), SideBg = B("#FFFFFF"), Card = B("#FFFFFF"), BarBg = B("#FFFFFF"), CardBorder = B("#DDE1E7"),
            Text = B("#1B1F24"), Muted = B("#5F6670"),
            Accent = B("#1D5BD6"), AccentHover = B("#1849B0"), OnAccent = B("#FFFFFF"), Accent2 = B("#1D5BD6"),
            NavSelected = B("#DFE8FC"), RowHover = B("#E9EDF3"), GhostHover = B("#EDF0F4"),
            WarnSoft = B("#FCF3DC"), PadBody = B("#E6EAF1"), PadPart = B("#FFFFFF"), PadLine = B("#757C87"),
            Ok = B("#1E9A57"), Warn = B("#946200"), Bad = B("#D13A3A"), NyaFur = B("#FFFFFF"),
        },
    };

    public static Palette P { get; private set; } = All["Midnight"];
    public static string Name { get; private set; } = "Midnight";

    public static IEnumerable<string> Names => All.Keys;

    public static Palette Get(string name) => All.GetValueOrDefault(name) ?? All["Midnight"];

    public static void Apply(string name)
    {
        P = Get(name);
        Name = All.ContainsKey(name) ? name : "Midnight";
    }

    static Palette MakeDark(string background, string accent, string accent2, string onAccent)
    {
        var (bg, strong) = (C(background), C(accent));
        var tint = Mix(strong, Colors.White, 0.5);
        var text = Mix(Colors.White, strong, 0.07);
        IBrush Lift(double by) => F(Mix(bg, tint, by));
        return new Palette
        {
            Bg = F(bg), SideBg = Lift(0.06), Card = Lift(0.09), BarBg = Lift(0.14), CardBorder = Lift(0.2),
            Text = F(text), Muted = F(Mix(bg, text, 0.68)),
            Accent = F(strong), AccentHover = F(Mix(strong, Colors.White, 0.2)), OnAccent = B(onAccent), Accent2 = B(accent2),
            NavSelected = F(Mix(bg, strong, 0.26)), RowHover = Lift(0.13), GhostHover = Lift(0.16),
            WarnSoft = F(Mix(bg, C(WarnColor), 0.17)), PadBody = Lift(0.17), PadPart = Lift(0.05), PadLine = Lift(0.55),
        };
    }

    static Color Mix(Color a, Color b, double part) => Color.FromRgb((byte)(a.R + (b.R - a.R) * part), (byte)(a.G + (b.G - a.G) * part), (byte)(a.B + (b.B - a.B) * part));
    static Color C(string hex) => Color.Parse(hex);
    static IBrush B(string hex) => F(C(hex));
    static IBrush F(Color c) => new ImmutableSolidColorBrush(c);
}
