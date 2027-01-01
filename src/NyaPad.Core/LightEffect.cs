namespace NyaPad.Core;

public static class LightEffect
{
    const double BreathSeconds = 4, RainbowSeconds = 8;
    static readonly Rgb Red = new(255, 0, 0);

    /// <summary>The color to show at a moment.</summary>
    public static Rgb At(LightSettings s, TimeSpan time, int? battery, bool charging)
    {
        var strength = s.Brightness / 100.0;
        if (s.LowBatteryWarning && !charging && battery <= NyaMood.LowBattery) return Red.Dim(strength);
        return s.Mode switch
        {
            LightMode.Breathing => s.Color.Dim(strength * (1 + Math.Cos(2 * Math.PI * Turn(time, BreathSeconds))) / 2),
            LightMode.Rainbow => Rgb.FromHue(360 * Turn(time, RainbowSeconds), 1).Dim(strength),
            _ => s.Color.Dim(strength),
        };
    }

    static double Turn(TimeSpan time, double seconds) => time.TotalSeconds % seconds / seconds;
}
