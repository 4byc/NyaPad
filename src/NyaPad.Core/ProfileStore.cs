using System.Text.Json;
using System.Text.Json.Serialization;

namespace NyaPad.Core;

/// <summary>Keeps the profile in a JSON file. A file that cannot be used is never lost: a copy stays next to it as ".bad".</summary>
public sealed class ProfileStore(string file)
{
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    bool unread;

    /// <summary>What to tell the user about the last <see cref="Load"/>, or null.</summary>
    public string? Problem { get; private set; }

    public Profile Load()
    {
        (Problem, unread) = (null, false);
        if (!File.Exists(file)) return Profile.Default;
        try
        {
            if (JsonSerializer.Deserialize<Profile>(File.ReadAllText(file), Json) is { } profile) return profile.Checked();
        }
        catch (JsonException) { }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            unread = true;
            Problem = "Pengaturan controllermu sedang dipakai program lain, jadi NyaPad memakai bawaan dulu. Buka ulang NyaPad untuk mencobanya lagi.";
            return Profile.Default;
        }
        Problem = "Pengaturan controllermu rusak, jadi NyaPad memakai bawaan. File lamanya disimpan sebagai profil.json.bad.";
        KeepCopy();
        return Profile.Default;
    }

    public void Save(Profile profile)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        if (unread) KeepCopy();
        unread = false;
        var temp = file + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(profile, Json));
        File.Move(temp, file, overwrite: true);
    }

    void KeepCopy()
    {
        try { File.Copy(file, file + ".bad", overwrite: true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // must not stop NyaPad from starting
    }
}
