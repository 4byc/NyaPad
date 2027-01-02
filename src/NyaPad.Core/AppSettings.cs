using System.Text.Json;

namespace NyaPad.Core;

public sealed record AppSettings(bool SetupDone = false, bool TrayHintShown = false, string Language = "en", string Theme = "Midnight", int IdleMinutes = 0, bool BatteryNotice = true, bool OtherPads = false, bool CheckUpdates = false)
{
    /// <summary>Light colors by player number, used while several play.</summary>
    public Dictionary<int, Rgb>? PlayerColors { get; init; }

    /// <summary>Which player every controller is, once the user has chosen.</summary>
    public Dictionary<string, int>? PlayerNumbers { get; init; }

    /// <summary>After how many unused minutes a Bluetooth controller may be switched off; 0 is never.</summary>
    public static readonly IReadOnlyList<int> IdleChoices = [0, 5, 10, 15, 30];

    static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    /// <summary>Damaged settings are kept next to the file as ".bad" and replaced by the defaults.</summary>
    public static AppSettings Load(string file)
    {
        if (!File.Exists(file)) return new AppSettings();
        try
        {
            try
            {
                if (JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(file)) is { } settings)
                    return settings with { IdleMinutes = IdleChoices.Contains(settings.IdleMinutes) ? settings.IdleMinutes : 0 };
            }
            catch (JsonException) { }
            File.Move(file, file + ".bad", overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Another program has the file open. NyaPad must still start.
        }
        return new AppSettings();
    }

    public void Save(string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var temp = file + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(this, Json));
        File.Move(temp, file, overwrite: true);
    }
}
