namespace NyaPad.Core;

/// <summary>Holds all profiles and decides which one is active. The pages edit the active one. A change is applied at once and written by <see cref="Flush"/>.</summary>
public sealed class ProfileKeeper(ProfileSetStore store, Action<Profile> apply, Action<string> log)
{
    bool failing;
    int? followed; // the profile whose game is running

    public ProfileSet Set { get; private set; } = ProfileSet.From(Profile.Default);
    public ProfileEntry Active { get; private set; } = ProfileSet.From(Profile.Default).Items[0];
    public Profile Current => Active.Profile;
    public bool Unsaved { get; private set; }

    public void Load()
    {
        Set = store.Load();
        Activate(Set.Selected);
    }

    public void Change(Func<Profile, Profile> change)
    {
        var next = change(Current);
        if (next == Current) return;
        Edit(Set.With(Active.Id, i => i with { Profile = next }));
        Activate(Active.Id);
    }

    /// <summary>Chosen by hand. During a game it stays until the game closes.</summary>
    public void Select(int id)
    {
        if (Set.Find(id) == null) return;
        if (Set.Selected != id) Edit(Set with { Selected = id });
        if (Active.Id != id) Activate(id);
    }

    /// <summary>Makes a copy of the active profile and selects it.</summary>
    public void Add(string name)
    {
        var (unique, n) = (name, 2);
        while (Set.Items.Any(i => i.Name == unique)) unique = $"{name} {n++}";
        var id = Set.Items.Max(i => i.Id) + 1;
        Edit(Set with { Items = [.. Set.Items, new ProfileEntry(id, unique, null, Current)] });
        Select(id);
    }

    public void Rename(int id, string name)
    {
        name = name.Trim();
        if (name != "") Update(id, i => i with { Name = name });
    }

    /// <param name="game">Process name, or null for none. Another profile that had it loses it.</param>
    public void SetGame(int id, string? game)
    {
        if (id == ProfileEntry.DefaultId) return;
        if (game != null && Set.Items.FirstOrDefault(i => i.Id != id && Same(i.Game, game)) is { } other) Update(other.Id, i => i with { Game = null });
        Update(id, i => i with { Game = game });
    }

    public void Delete(int id)
    {
        if (id == ProfileEntry.DefaultId || Set.Find(id) == null) return;
        Edit(new ProfileSet(Set.Selected == id ? ProfileEntry.DefaultId : Set.Selected, [.. Set.Items.Where(i => i.Id != id)]));
        if (followed == id) followed = null;
        if (Active.Id == id) Activate(Set.Selected);
    }

    /// <summary>Switches to a game's profile when it starts, and back when it closes.</summary>
    /// <param name="running">The names of all running processes.</param>
    public void Follow(IEnumerable<string> running)
    {
        var names = running.ToHashSet(StringComparer.OrdinalIgnoreCase);
        bool Runs(ProfileEntry? i) => i?.Game != null && names.Contains(i.Game);

        if (followed is { } id && Runs(Set.Find(id))) return;
        var next = Set.Items.FirstOrDefault(Runs);
        if (next == null && followed == null) return;
        // A game's profile chosen by hand, for example to edit it, is not one to return to
        if (followed != null && Set.Selected == followed) Edit(Set with { Selected = ProfileEntry.DefaultId });
        followed = next?.Id;
        var target = next?.Id ?? Set.Selected;
        if (Active.Id == target) return;
        Activate(target);
        log($"Profile: {target}{(next == null ? "" : $" for {next.Game}")}");
    }

    static bool Same(string? a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    void Update(int id, Func<ProfileEntry, ProfileEntry> change)
    {
        if (id == ProfileEntry.DefaultId || Set.Find(id) is not { } old || change(old) == old) return;
        Edit(Set.With(id, change));
        Active = Set.Find(Active.Id)!;
    }

    void Edit(ProfileSet next) => (Set, Unsaved) = (next, true);

    void Activate(int id)
    {
        Active = Set.Find(id) ?? Set.Items[0];
        apply(Current);
    }

    /// <summary>A save that fails stays unsaved, so the next flush tries again.</summary>
    public void Flush()
    {
        if (!Unsaved) return;
        try
        {
            store.Save(Set);
            Unsaved = false;
            failing = false;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            if (!failing) log($"Settings not saved: {e.Message}");
            failing = true;
        }
    }
}
