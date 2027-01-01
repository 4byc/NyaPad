using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace NyaPad.App;

/// <summary>The only place with color codes: Nyanitor's Midnight theme. XAML uses the same colors through DynamicResource keys.</summary>
static class Theme
{
    public static readonly Brush
        Bg = B("#17121F"), SideBg = B("#1C1626"), Card = B("#221A2E"), BarBg = B("#2B2138"), CardBorder = B("#3A2D4C"),
        Text = B("#F3ECF8"), Muted = B("#B6A8C8"),
        Accent = B("#FF5FA2"), AccentHover = B("#FF7FB6"), OnAccent = B("#2A0D1C"), Accent2 = B("#7CC8FF"),
        NavSelected = B("#3B2341"), RowHover = B("#2B2138"), GhostHover = B("#30253F"),
        Ok = B("#4ADE80"), Warn = B("#FFC44D"), Bad = B("#FF6B6B"), OnStatus = B("#17121F"),
        WarnSoft = B("#3A2E12"), BadSoft = B("#3F1A22"),
        NyaFur = B("#F3ECF8"), NyaLine = B("#2A1E38"), NyaGlass = B("#7CC8FF"), NyaCheek = B("#FF5FA2"),
        AccentSoft = B("#5A2247"), AccentSoftHover = B("#6A2A54"),
        PadBody = B("#2E2440"), PadPart = B("#1C1626"), PadLine = B("#85779A");

    static SolidColorBrush B(string hex)
    {
        var b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
        b.Freeze();
        return b;
    }

    public static void Apply(ResourceDictionary r)
    {
        r["ContentBg"] = Bg;
        r["SideBg"] = SideBg;
        r["CardBg"] = Card;
        r["CardBorder"] = CardBorder;
        r["Text"] = Text;
        r["Muted"] = Muted;
        r["Accent"] = Accent;
        r["AccentHover"] = AccentHover;
        r["OnAccent"] = OnAccent;
        r["RowHover"] = RowHover;
        r["NavSelected"] = NavSelected;
        r["GhostHover"] = GhostHover;
        r["FocusRing"] = Accent2;
    }

    /// <summary>Dark window frame (Windows 10 20H1 and later) with round corners.</summary>
    public static void DarkTitleBar(Window w)
    {
        int on = 1;
        _ = DwmSetWindowAttribute(new WindowInteropHelper(w).Handle, 20, ref on, sizeof(int));
        var round = 2; // Windows 11: rounded corners also without the normal title bar
        _ = DwmSetWindowAttribute(new WindowInteropHelper(w).Handle, 33, ref round, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
}
