namespace NyaPad.Core;

/// <summary>Holds all profiles and decides which one is active. The pages edit the active one. A change is applied at once and written by <see cref="Flush"/>.</summary>
public sealed class ProfileKeeper(ProfileSetStore store, Action<Profile> apply, Action<string> log)
{
    bool failing;
    static readonly TimeSpan ReopenTime = TimeSpan.FromSeconds(60);

    int? followed; // the profile whose game is running
    TimeSpan? closedAt; // when that game closed, while its profile waits for it to be opened again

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
        if (closedAt != null) (followed, closedAt) = (null, null); // the game is gone, so this choice stays
        else if (Active.Id == id) return; // nothing was chosen, also when a game brought this profile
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
        if (followed == id) (followed, closedAt) = (null, null);
        if (Active.Id == id) Activate(Set.Selected);
    }

    /// <summary>A game's profile is active because of that game, so <see cref="Follow"/> must go on.</summary>
    public bool Following => followed != null;

    /// <summary>Switches to a game's profile when it starts, and back when it closes. When that changes the mode, it waits a minute:
    /// a game that only looks for controllers at its start must find the same one when it is opened again.</summary>
    /// <param name="running">The names of all running processes.</param>
    /// <param name="now">From any clock that only goes forward.</param>
    public void Follow(IEnumerable<string> running, TimeSpan now = default)
    {
        var names = running.ToHashSet(StringComparer.OrdinalIgnoreCase);
        bool Runs(ProfileEntry? i) => i?.Game != null && names.Contains(i.Game);

        if (followed is { } id && Runs(Set.Find(id)))
        {
            closedAt = null;
            return;
        }
        var next = Set.Items.FirstOrDefault(Runs);
        if (next == null && followed == null) return;
        if (next == null && Active.Id == followed && Active.Game != null && Set.Find(Set.Selected == followed ? ProfileEntry.DefaultId : Set.Selected)!.Profile.Output != Current.Output)
        {
            closedAt ??= now;
            if (now - closedAt < ReopenTime) return;
        }
        closedAt = null;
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

    /// <summary>A save that fails stays unsaved, so the next flush tries again. A file that could not be read is read again first.</summary>
    public void Flush()
    {
        if (store.Unread)
        {
            var set = store.Load();
            if (store.Unread) return;
            log("Settings read");
            (Set, Unsaved, followed, closedAt) = (set, false, null, null);
            Activate(Set.Selected);
            return;
        }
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
