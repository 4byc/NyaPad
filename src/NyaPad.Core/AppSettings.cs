using System.Text.Json;

namespace NyaPad.Core;

public sealed record AppSettings(bool SetupDone = false, bool TrayHintShown = false, string Language = "en", string Theme = "Midnight")
{
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    /// <summary>Damaged settings are kept next to the file as ".bad" and replaced by the defaults.</summary>
    public static AppSettings Load(string file)
    {
        if (!File.Exists(file)) return new AppSettings();
        try
        {
            try
            {
                if (JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(file)) is { } settings) return settings;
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
