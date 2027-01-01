using System.Text.Json.Serialization;

namespace NyaPad.Core;

/// <summary>A named profile, and the program that switches to it. Game is a process name, so without ".exe"; File is where it was last seen, only for its icon.</summary>
public sealed record ProfileEntry(int Id, string Name, string? Game, Profile Profile, string? File = null)
{
    public const int DefaultId = 0;

    [JsonIgnore] public bool IsDefault => Id == DefaultId;
    [JsonIgnore] public string Title => IsDefault ? L.T("Default", "Bawaan") : Name;
}

/// <summary>All profiles and the one chosen by hand. The first is always the default one, which has no game.</summary>
public sealed record ProfileSet(int Selected, IReadOnlyList<ProfileEntry> Items)
{
    public static ProfileSet From(Profile profile) => new(ProfileEntry.DefaultId, [new ProfileEntry(ProfileEntry.DefaultId, "", null, profile)]);

    public ProfileEntry? Find(int id) => Items.FirstOrDefault(i => i.Id == id);

    public ProfileSet With(int id, Func<ProfileEntry, ProfileEntry> change) => this with { Items = [.. Items.Select(i => i.Id == id ? change(i) : i)] };

    /// <summary>The same profiles in a usable shape; files can be edited by hand.</summary>
    public ProfileSet Checked()
    {
        var items = (Items ?? []).Where(i => i != null).DistinctBy(i => i.Id).ToList();
        var first = items.Find(i => i.IsDefault);
        var set = From((first?.Profile ?? Profile.Default).Checked());
        var games = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        set = set with
        {
            Items = [.. set.Items, .. items.Where(i => !i.IsDefault).Select(i => i with
            {
                Name = string.IsNullOrWhiteSpace(i.Name) ? $"Profile {i.Id}" : i.Name,
                Game = !string.IsNullOrWhiteSpace(i.Game) && games.Add(i.Game) ? i.Game : null,
                Profile = (i.Profile ?? Profile.Default).Checked(),
            })],
        };
        return set.Find(Selected) == null ? set : set with { Selected = Selected };
    }
}
