using System.Text.Json;
using System.Text.Json.Serialization;

namespace NyaPad.Core;

/// <summary>Keeps one thing in a JSON file. A file that cannot be used is never lost: a copy stays next to it as ".bad".</summary>
public class JsonStore<T>(string file, T standard, Func<T, T> check) where T : class
{
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter(allowIntegerValues: false) } };

    /// <summary>The file is there but could not be opened. Load it again later, and do not save before that.</summary>
    public bool Unread { get; protected set; }

    /// <summary>What to tell the user about the last <see cref="Load"/>, or null.</summary>
    public string? Problem { get; protected set; }

    public T Load()
    {
        (Problem, Unread) = (null, false);
        if (!File.Exists(file)) return Missing();
        try
        {
            if (JsonSerializer.Deserialize<T>(File.ReadAllText(file), Json) is { } value) return check(value);
        }
        catch (JsonException) { }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Unread = true;
            Problem = L.T("Another program is using your controller settings file, so NyaPad is using the defaults until it can read the file. Changes you make before that are not kept.", "Pengaturan controllermu sedang dipakai program lain, jadi NyaPad memakai bawaan sampai filenya bisa dibaca. Perubahan sebelum itu tidak tersimpan.");
            return standard;
        }
        Problem = L.T($"Your controller settings file is damaged, so NyaPad is using the defaults. The old file was kept as {Path.GetFileName(file)}.bad.", $"Pengaturan controllermu rusak, jadi NyaPad memakai bawaan. File lamanya disimpan sebagai {Path.GetFileName(file)}.bad.");
        KeepCopy();
        return standard;
    }

    public void Save(T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        if (Unread && File.Exists(file)) File.Copy(file, file + ".bad", overwrite: true); // no copy, no save
        Unread = false;
        var temp = file + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(value, Json));
        File.Move(temp, file, overwrite: true);
    }

    /// <summary>What to use when there is no file yet.</summary>
    protected virtual T Missing() => standard;

    void KeepCopy()
    {
        try { File.Copy(file, file + ".bad", overwrite: true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // must not stop NyaPad from starting
    }
}

/// <summary>The single profile that NyaPad had before there were several.</summary>
public sealed class ProfileStore(string file) : JsonStore<Profile>(file, Profile.Default, p => p.Checked());

/// <param name="oldFile">Becomes the default profile when <paramref name="file"/> does not exist yet. It is only read.</param>
public sealed class ProfileSetStore(string file, string oldFile) : JsonStore<ProfileSet>(file, ProfileSet.From(Profile.Default), s => s.Checked())
{
    protected override ProfileSet Missing()
    {
        var old = new ProfileStore(oldFile);
        var set = ProfileSet.From(old.Load());
        (Problem, Unread) = (old.Problem, old.Unread);
        return set;
    }
}
