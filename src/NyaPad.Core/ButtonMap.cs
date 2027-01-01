using System.Text.Json;
using System.Text.Json.Serialization;

namespace NyaPad.Core;

public enum PadInput { Cross, Circle, Square, Triangle, L1, R1, L2, R2, L3, R3, Share, Options, PS, Touchpad, Up, Down, Left, Right }

/// <summary>What each button does. Never changes; <see cref="With"/> makes a new one. In a file: only the changed buttons.</summary>
[JsonConverter(typeof(ButtonMapJson))]
public sealed class ButtonMap : IEquatable<ButtonMap>
{
    public static readonly PadInput[] Inputs = Enum.GetValues<PadInput>();
    public static readonly ButtonMap Default = new([.. Inputs.Select(i => (PadInput?)i)]);

    readonly PadInput?[] targets;

    ButtonMap(PadInput?[] targets) => this.targets = targets;

    /// <summary>The button it acts as, or null for nothing.</summary>
    public PadInput? this[PadInput from] => targets[(int)from];

    public ButtonMap With(PadInput from, PadInput? to)
    {
        var next = targets.ToArray();
        next[(int)from] = to;
        return new ButtonMap(next);
    }

    public bool Equals(ButtonMap? other) => other != null && targets.AsSpan().SequenceEqual(other.targets);
    public override bool Equals(object? other) => Equals(other as ButtonMap);
    public override int GetHashCode() => targets.Aggregate(0, HashCode.Combine);
}

sealed class ButtonMapJson : JsonConverter<ButtonMap>
{
    const string Off = "Off";

    public override ButtonMap Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
        (JsonSerializer.Deserialize<Dictionary<string, string>>(ref reader, options) ?? [])
        .Aggregate(ButtonMap.Default, (map, change) => map.With(Parse(change.Key), change.Value == Off ? null : Parse(change.Value)));

    public override void Write(Utf8JsonWriter writer, ButtonMap value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        foreach (var from in ButtonMap.Inputs)
            if (value[from] != from) writer.WriteString(from.ToString(), value[from]?.ToString() ?? Off);
        writer.WriteEndObject();
    }

    static PadInput Parse(string? name) =>
        Array.Find(ButtonMap.Inputs, i => i.ToString() == name) is var found && found.ToString() == name
            ? found : throw new JsonException($"Unknown button: {name}");
}
