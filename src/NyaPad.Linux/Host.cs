using NyaPad.Core;
using NyaPad.Linux.Devices;

namespace NyaPad.Linux;

/// <summary>Everything behind the window: the engine, the profile and the settings.</summary>
sealed class Host : IDisposable
{
    readonly string settingsFile;

    public PadEngine Engine { get; }
    public ProfileKeeper Keeper { get; }
    public AppSettings Settings { get; private set; }

    /// <summary>Something about the settings file that the user should know.</summary>
    public string? FileProblem { get; }

    /// <param name="folder">Where the settings are.</param>
    public Host(string folder)
    {
        settingsFile = Path.Combine(folder, "settings.json");
        Settings = AppSettings.Load(settingsFile);
        L.Use(Settings.Language);
        Engine = new PadEngine(() => EngineFactory.Build(Program.Log.Write), Program.Processes, Program.Log.Write);
        var store = new ProfileSetStore(Path.Combine(folder, "profiles.json"), Path.Combine(folder, "profile.json"));
        // Only the Xbox mode exists on Linux yet
        Keeper = new ProfileKeeper(store, p => Engine.Profile = p with { Output = OutputMode.Xbox }, Program.Log.Write);
        Keeper.Load();
        FileProblem = store.Problem;
    }

    public void Change(Func<AppSettings, AppSettings> change)
    {
        Settings = change(Settings);
        try { Settings.Save(settingsFile); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Program.Log.Write($"Settings not saved: {e.Message}"); }
    }

    public void Dispose()
    {
        Engine.Dispose();
        Keeper.Flush();
    }
}
