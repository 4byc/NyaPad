namespace NyaPad.Core;

/// <summary>Holds the profile the pages edit. A change is applied at once and written by <see cref="Flush"/>.</summary>
public sealed class ProfileKeeper(ProfileStore store, Action<Profile> apply, Action<string> log)
{
    bool failing;

    public Profile Current { get; private set; } = Profile.Default;
    public bool Unsaved { get; private set; }

    public void Load()
    {
        Current = store.Load();
        apply(Current);
    }

    public void Change(Func<Profile, Profile> change)
    {
        var next = change(Current);
        if (next == Current) return;
        Current = next;
        Unsaved = true;
        apply(next);
    }

    /// <summary>A save that fails stays unsaved, so the next flush tries again.</summary>
    public void Flush()
    {
        if (!Unsaved) return;
        try
        {
            store.Save(Current);
            Unsaved = false;
            failing = false;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            if (!failing) log($"Pengaturan belum tersimpan: {e.Message}");
            failing = true;
        }
    }
}
