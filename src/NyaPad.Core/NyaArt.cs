namespace NyaPad.Core;

/// <summary>Reads Nya's pixel art from assets/nya.txt: the [base] layer, then a mood layer.</summary>
public static class NyaArt
{
    public const int Size = 16;

    /// <summary>16 rows × 16 characters: . empty, o outline, w fur, g glasses, p cheeks.</summary>
    public static string[] Face(Mood mood, string source)
    {
        var layers = Parse(source);
        var face = Layer(layers, "base").Select(r => r.ToCharArray()).ToArray();
        var top = Layer(layers, mood.ToString().ToLowerInvariant());
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
                if (top[y][x] != '.') face[y][x] = top[y][x];
        return face.Select(r => new string(r)).ToArray();
    }

    static Dictionary<string, List<string>> Parse(string source)
    {
        var layers = new Dictionary<string, List<string>>();
        List<string>? current = null;
        foreach (var raw in source.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;
            if (line.StartsWith('[') && line.EndsWith(']')) layers[line[1..^1]] = current = [];
            else current?.Add(line);
        }
        return layers;
    }

    static List<string> Layer(Dictionary<string, List<string>> layers, string name)
    {
        if (!layers.TryGetValue(name, out var rows) || rows.Count != Size || rows.Any(r => r.Length != Size))
            throw new FormatException($"nya.txt: layer [{name}] must be {Size} rows of {Size} characters.");
        return rows;
    }
}
