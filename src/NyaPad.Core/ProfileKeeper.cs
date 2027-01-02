namespace NyaPad.Core;

/// <summary>Holds all profiles and decides which one is active. The pages edit the active one. A change is applied at once and written by <see cref="Flush"/>.</summary>
public sealed class ProfileKeeper(ProfileSetStore store, Action<Profile> apply, Action<string> log)
{
    bool failing;
    int editing = 1;
    static readonly TimeSpan ReopenTime = TimeSpan.FromSeconds(60);

    int? followed; // the profile whose game is running
    string? followedGame; // and that game
    readonly List<(int Id, string Game)> open = []; // open apps that have a profile, the newest last
    TimeSpan? closedAt; // when that game closed, while its profile waits for it to be opened again

    public ProfileSet Set { get; private set; } = ProfileSet.From(Profile.Default);
    public ProfileEntry Active { get; private set; } = ProfileSet.From(Profile.Default).Items[0];
    public Profile Current => Active.Profile;
    public bool Unsaved { get; private set; }

    /// <summary>The profiles of the players that have their own one; called after every change.</summary>
    public event Action<IReadOnlyDictionary<int, Profile>>? PlayersChanged;
    public event Action<int>? EditingChanged;

    /// <summary>The player whose profile <see cref="Change"/> edits. For player 1 that is the active one.</summary>
    public int Editing
    {
        get => editing;
        set
        {
            if (editing == value) return;
            editing = value;
            EditingChanged?.Invoke(value);
        }
    }

    public ProfileEntry Edited => Of(Editing);

    /// <summary>The profile a player uses.</summary>
    public ProfileEntry Of(int player) => player > 1 && Set.Players?.TryGetValue(player, out var id) == true && Set.Find(id) is { } own ? own : Active;

    public bool HasOwn(int player) => player > 1 && Set.Players?.ContainsKey(player) == true;

    /// <summary>Gives a player a profile; null is the active one again. Player 1 always has the active one, so for that player it is selected.</summary>
    public void Assign(int player, int? id)
    {
        if (id is { } known && Set.Find(known) == null) return;
        if (player <= 1)
        {
            if (id is { } chosen) Select(chosen);
            return;
        }
        if ((HasOwn(player) ? Set.Players![player] : null as int?) == id) return;
        var players = new Dictionary<int, int>(Set.Players ?? new Dictionary<int, int>());
        if (id is { } own) players[player] = own;
        else players.Remove(player);
        Edit(Set with { Players = players });
    }

    /// <summary>Copies the profile a player has now into a new one, only for that player.</summary>
    public void MakeOwn(int player)
    {
        if (player > 1) Assign(player, Create($"P{player}", Of(player).Profile));
    }

    public void Load()
    {
        Set = store.Load();
        Activate(Set.Selected);
        TellPlayers();
    }

    public void Change(Func<Profile, Profile> change)
    {
        var (id, now) = (Edited.Id, Edited.Profile);
        var next = change(now);
        if (next == now) return;
        Edit(Set.With(id, i => i with { Profile = next }));
        if (id == Active.Id) Activate(id);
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
    public void Add(string name) => Add(name, Current);

    void Add(string name, Profile from) => Select(Create(name, from));

    int Create(string name, Profile from)
    {
        var (unique, n) = (name, 2);
        while (Set.Items.Any(i => i.Name == unique)) unique = $"{name} {n++}";
        var id = Set.Items.Max(i => i.Id) + 1;
        Edit(Set with { Items = [.. Set.Items, new ProfileEntry(id, unique, null, from)] });
        return id;
    }

    /// <summary>An open app was chosen: uses its profile, or makes one for it with the default settings.</summary>
    /// <param name="game">Process name.</param>
    public void Pick(string game, string name, string? file)
    {
        if (Set.Items.FirstOrDefault(i => i.Has(game)) is { } known)
        {
            AddGame(known.Id, game, file);
            Select(known.Id);
            return;
        }
        Add(name, Set.Items[0].Profile);
        AddGame(Active.Id, game, file);
    }

    /// <summary>Whether the app of this profile is open, as of the last <see cref="Follow"/>.</summary>
    public bool IsLive(int id) => open.Exists(o => o.Id == id);

    public void Rename(int id, string name)
    {
        name = name.Trim();
        if (name != "") Update(id, i => i with { Name = name });
    }

    /// <summary>Another profile that had this game loses it. A game that is already here only gets its file.</summary>
    /// <param name="game">Process name.</param>
    public void AddGame(int id, string game, string? file = null)
    {
        if (id == ProfileEntry.DefaultId || Set.Find(id) is not { } p) return;
        if (p.Has(game))
        {
            if (file != null && p.Games.First(g => Same(g.Name, game)).File != file)
                Update(id, i => i.With(i.Games.Select(g => Same(g.Name, game) ? g with { File = file } : g)));
            return;
        }
        if (Set.Items.FirstOrDefault(i => i.Has(game)) is { } other) RemoveGame(other.Id, game);
        Update(id, i => i.With(i.Games.Append(new GameLink(game, file))));
    }

    public void RemoveGame(int id, string game) => Update(id, i => i.Has(game) ? i.With(i.Games.Where(g => !Same(g.Name, game))) : i);

    public void Delete(int id)
    {
        if (id == ProfileEntry.DefaultId || Set.Find(id) == null) return;
        Edit(Set with { Selected = Set.Selected == id ? ProfileEntry.DefaultId : Set.Selected, Items = [.. Set.Items.Where(i => i.Id != id)], Players = Set.Players?.Where(p => p.Value != id).ToDictionary() });
        if (followed == id) (followed, closedAt) = (null, null);
        if (Active.Id == id) Activate(Set.Selected);
    }

    /// <summary>A game's profile is active because of that game, so <see cref="Follow"/> must go on.</summary>
    public bool Following => followed != null;

    /// <summary>Switches to a game's profile when it starts, and back when it closes. Of several open ones the newest counts. When that changes the mode, it waits a minute:
    /// a game that only looks for controllers at its start must find the same one when it is opened again.</summary>
    /// <param name="running">The names of all running processes.</param>
    /// <param name="now">From any clock that only goes forward.</param>
    public void Follow(IEnumerable<string> running, TimeSpan now = default)
    {
        var names = running.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var live = Set.Items.SelectMany(i => i.Games.Where(g => names.Contains(g.Name)).Select(g => (i.Id, Game: g.Name))).ToList();
        var opened = live.Except(open).ToList();
        open.RemoveAll(o => !live.Contains(o));
        open.AddRange(opened);

        if (opened.Count == 0 && followed == null) return;
        if (opened.Count == 0 && IsLive(followed!.Value))
        {
            followedGame = open.FindLast(o => o.Id == followed).Game;
            closedAt = null;
            return;
        }
        int? next = open.Count > 0 ? open[^1].Id : null;
        var target = next ?? (Set.Selected == followed ? ProfileEntry.DefaultId : Set.Selected);
        if (opened.Count == 0 && Active.Id == followed && Active.Has(followedGame ?? "") && Set.Find(target)!.Profile.Output != Current.Output)
        {
            closedAt ??= now;
            if (now - closedAt < ReopenTime) return;
        }
        closedAt = null;
        // A game's profile chosen by hand, for example to edit it, is not one to return to
        if (followed != null && Set.Selected == followed) Edit(Set with { Selected = ProfileEntry.DefaultId });
        (followed, followedGame) = (next, next == null ? null : open[^1].Game);
        if (Active.Id == target) return;
        Activate(target);
        log($"Profile: {target}{(next == null ? "" : $" for {followedGame}")}");
    }

    static bool Same(string? a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    void Update(int id, Func<ProfileEntry, ProfileEntry> change)
    {
        if (id == ProfileEntry.DefaultId || Set.Find(id) is not { } old || change(old) == old) return;
        Edit(Set.With(id, change));
        Active = Set.Find(Active.Id)!;
    }

    void Edit(ProfileSet next)
    {
        (Set, Unsaved) = (next, true);
        TellPlayers();
    }

    void TellPlayers() => PlayersChanged?.Invoke((Set.Players ?? new Dictionary<int, int>()).ToDictionary(p => p.Key, p => Of(p.Key).Profile));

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
            open.Clear();
            Activate(Set.Selected);
            TellPlayers();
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
