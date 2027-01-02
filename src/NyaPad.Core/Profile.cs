using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NyaPad.Core;

[JsonConverter(typeof(RgbJson))]
public readonly record struct Rgb(byte R, byte G, byte B)
{
    /// <summary>A color at full strength. Hue is 0 to 360, saturation 0 (white) to 1.</summary>
    public static Rgb FromHue(double hue, double saturation)
    {
        byte Channel(double n)
        {
            var k = (n + hue / 60) % 6;
            return (byte)Math.Round(255 * (1 - saturation * Math.Clamp(Math.Min(k, 4 - k), 0, 1)));
        }
        return new Rgb(Channel(5), Channel(3), Channel(1));
    }

    public (double Hue, double Saturation) ToHue()
    {
        double max = Math.Max(R, Math.Max(G, B)), range = max - Math.Min(R, Math.Min(G, B));
        if (range == 0) return (0, 0);
        var hue = max == R ? (G - B) / range : max == G ? 2 + (B - R) / range : 4 + (R - G) / range;
        return ((hue * 60 + 360) % 360, range / max);
    }

    public Rgb Dim(double factor) => new(Scale(R, factor), Scale(G, factor), Scale(B, factor));

    static byte Scale(byte value, double factor) => (byte)Math.Round(value * factor, MidpointRounding.AwayFromZero);

    public override string ToString() => $"#{R:X2}{G:X2}{B:X2}";
}

sealed class RgbJson : JsonConverter<Rgb>
{
    public override Rgb Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        var text = reader.TokenType == JsonTokenType.String ? reader.GetString()! : "";
        if (text.Length != 7 || text[0] != '#' || !int.TryParse(text.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var v))
            throw new JsonException("Unknown color");
        return new Rgb((byte)(v >> 16), (byte)(v >> 8), (byte)v);
    }

    public override void Write(Utf8JsonWriter writer, Rgb value, JsonSerializerOptions options) => writer.WriteStringValue(value.ToString());
}

public enum LightMode { Solid, Breathing, Rainbow }

public sealed record LightSettings
{
    public Rgb Color { get; init; } = new(0, 0, 255);
    public int Brightness { get; init; } = 100; // 0 to 100
    public LightMode Mode { get; init; }
    public bool LowBatteryWarning { get; init; }
}

public enum StickCurve { Linear, Smooth, Fast }

public sealed record StickSettings
{
    public const int MaxDeadZone = 40;
    public int DeadZone { get; init; } // percent
    public StickCurve Curve { get; init; }
}

/// <summary>Everything the user can set for the controller. Never changes; it is replaced as a whole.</summary>
public sealed record Profile
{
    public static readonly Profile Default = new();
    public OutputMode Output { get; init; }
    public LightSettings Light { get; init; } = new();
    public ButtonMap Buttons { get; init; } = ButtonMap.Default;
    public StickSettings LeftStick { get; init; } = new();
    public StickSettings RightStick { get; init; } = new();
    public int Rumble { get; init; } = 100; // 0 to 100
    public TouchpadSettings Touchpad { get; init; } = new();
    public GyroSettings Gyro { get; init; } = new();
    public TriggerSettings Triggers { get; init; } = new();

    /// <summary>The same profile with every value in its allowed range; files can be edited by hand.</summary>
    public Profile Checked()
    {
        var light = Light ?? new LightSettings();
        return this with
        {
            Light = light with { Brightness = Math.Clamp(light.Brightness, 0, 100) },
            Buttons = Buttons ?? ButtonMap.Default,
            LeftStick = Checked(LeftStick),
            RightStick = Checked(RightStick),
            Rumble = Math.Clamp(Rumble, 0, 100),
            Touchpad = (Touchpad ?? new()) with { Speed = Math.Clamp(Touchpad?.Speed ?? 50, 1, 100) },
            Gyro = (Gyro ?? new()) with { Speed = Math.Clamp(Gyro?.Speed ?? 50, 1, 100) },
            Triggers = (Triggers ?? new()) with { Strength = Math.Clamp(Triggers?.Strength ?? 60, 1, 100) },
        };
    }

    static StickSettings Checked(StickSettings? s) =>
        s == null ? new StickSettings() : s with { DeadZone = Math.Clamp(s.DeadZone, 0, StickSettings.MaxDeadZone) };
}
