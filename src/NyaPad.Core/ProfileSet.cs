using System.Text.Json.Serialization;

namespace NyaPad.Core;

/// <summary>A program that switches to a profile. Name is a process name, so without ".exe"; File is where it was last seen, only for its icon.</summary>
public sealed record GameLink(string Name, string? File = null);

/// <summary>A named profile, and the programs that switch to it. Game and File are the first one and More the others, so that older versions can read the file too.</summary>
public sealed record ProfileEntry(int Id, string Name, string? Game, Profile Profile, string? File = null)
{
    public IReadOnlyList<GameLink> More { get; init; } = [];

    [JsonIgnore] public IEnumerable<GameLink> Games => Game == null ? More ?? [] : [new GameLink(Game, File), .. More ?? []];

    public bool Has(string game) => Games.Any(g => string.Equals(g.Name, game, StringComparison.OrdinalIgnoreCase));

    public ProfileEntry With(IEnumerable<GameLink> games)
    {
        var all = games.ToList();
        return this with { Game = all.FirstOrDefault()?.Name, File = all.FirstOrDefault()?.File, More = all.Count > 1 ? all[1..] : [] };
    }

    public const int DefaultId = 0;

    [JsonIgnore] public bool IsDefault => Id == DefaultId;
    [JsonIgnore] public string Title => IsDefault ? L.T("Default", "Bawaan") : Name;
}

/// <summary>All profiles and the one chosen by hand. The first is always the default one, which has no game.</summary>
public sealed record ProfileSet(int Selected, IReadOnlyList<ProfileEntry> Items)
{
    /// <summary>Profile ids by player number, for players that don't use the active profile. Player 1 always does.</summary>
    public IReadOnlyDictionary<int, int>? Players { get; init; }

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
            Items = [.. set.Items, .. items.Where(i => !i.IsDefault).Select(i => i.With(i.Games.Where(g => !string.IsNullOrWhiteSpace(g?.Name) && games.Add(g.Name))) with
            {
                Name = string.IsNullOrWhiteSpace(i.Name) ? $"Profile {i.Id}" : i.Name,
                Profile = (i.Profile ?? Profile.Default).Checked(),
            })],
        };
        set = set with { Players = (Players ?? new Dictionary<int, int>()).Where(p => p.Key > 1 && set.Find(p.Value) != null).ToDictionary() };
        return set.Find(Selected) == null ? set : set with { Selected = Selected };
    }
}
