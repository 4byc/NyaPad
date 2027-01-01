using System.Text.Json;

namespace NyaPad.Core;

/// <summary>Remembers on disk which devices NyaPad hid, so they can be shown again after a crash.</summary>
public sealed class HiddenLedger(string filePath)
{
    /// <summary>Where a damaged file was moved to, if Load found one.</summary>
    public string? DamagedCopy { get; private set; }

    public IReadOnlyList<string> Load()
    {
        if (!File.Exists(filePath)) return [];
        try
        {
            var ids = JsonSerializer.Deserialize<List<string?>>(File.ReadAllText(filePath));
            if (ids != null && !ids.Contains(null)) return ids!;
        }
        catch (JsonException) { }
        DamagedCopy = filePath + ".bad";
        File.Move(filePath, DamagedCopy, overwrite: true);
        return [];
    }

    public void Add(string id)
    {
        var ids = Load();
        if (!ids.Contains(id, StringComparer.OrdinalIgnoreCase)) Save([.. ids, id]);
    }

    public void Remove(string id) => Save([.. Load().Where(i => !i.Equals(id, StringComparison.OrdinalIgnoreCase))]);

    void Save(List<string> ids)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(filePath))!);
        var temp = filePath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(ids));
        File.Move(temp, filePath, overwrite: true);
    }
}
