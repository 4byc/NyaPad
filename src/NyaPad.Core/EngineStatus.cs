namespace NyaPad.Core;

public enum EngineState { Stopped, Starting, Running, DriverMissing, Failed }

public enum Driver { ViGEmBus, HidHide, Uinput }

public sealed class DriverMissingException(Driver driver) : Exception($"{driver} not found")
{
    public Driver Driver => driver;
}

/// <summary>The real controller could not be hidden, so it must not be used: games would see it twice.</summary>
public sealed class HideFailedException(string message, Exception inner) : Exception(message, inner);

/// <summary>What usually stands in the way when a real controller can't be hidden.</summary>
public static class HideHelp
{
    public static string Close => OperatingSystem.IsLinux()
        ? L.T("Close other programs that use the controller", "Tutup program lain yang memakai controller ini")
        : L.T("Close HidHide Configuration Client if it's open", "Tutup HidHide Configuration Client kalau sedang terbuka");
}

/// <summary>A real controller may still be hidden from games.</summary>
public sealed class RestoreFailedException(IEnumerable<Exception> errors) : AggregateException(errors);

/// <summary>Everything the window needs to know. Never changes; the engine replaces it as a whole.</summary>
public sealed record EngineStatus(
    EngineState State,
    Driver? MissingDriver = null,
    string? Error = null,
    PadInfo? Pad = null,
    int? Battery = null,
    bool WaitingForReturn = false,
    PadState Input = default,
    double DelayMs = 0,
    double MaxDelayMs = 0,
    string? Problem = null,
    bool RestoreFailed = false,
    Rgb Light = default,
    OutputMode Output = OutputMode.Xbox,
    TimeSpan? IdleLeft = null)
{
    public IReadOnlyList<string> Conflicts { get; init; } = [];
    public bool Charging { get; init; }
    public IReadOnlyList<PlayerStatus> Players { get; init; } = [];

    /// <summary>The status with the controller of this player in place of the first one's. Input, light and delay are those of the watched player.</summary>
    public EngineStatus For(int number)
    {
        var player = Players.FirstOrDefault(p => p.Number == number);
        if (player == null && number <= 1 && Pad == null) return this;
        if (player is { Connected: true } && player.Pad.Id == Pad?.Id) return Output == player.Mode ? this : this with { Output = player.Mode };
        return player is { Connected: true }
            ? this with { Pad = player.Pad, Battery = player.Battery, Charging = player.Charging, IdleLeft = null, WaitingForReturn = false, Output = player.Mode }
            : this with { Pad = null, Battery = null, Charging = false, IdleLeft = null, WaitingForReturn = player != null, Input = default, Output = player?.Mode ?? Output };
    }

    /// <summary>The conflicts worth a warning all the time.</summary>
    public IEnumerable<string> Rivals => Conflicts.Where(c => c != ConflictCheck.Steam);
}

/// <summary>What the engine runs on. Resources are disposed last.</summary>
public sealed record EngineParts(
    Func<OutputMode, IVirtualPad> CreatePad, IDeviceHider Hider, Func<IPadSource> CreateSource,
    int Restored, string? DamagedLedger, IDisposable Resources, IMouse Mouse);

public sealed record EngineTiming(TimeSpan KeepAlive, TimeSpan Battery, TimeSpan Conflicts, TimeSpan Delay, TimeSpan LightRepeat)
{
    public static readonly EngineTiming Default = new(TimeSpan.FromSeconds(60), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(10));
}

/// <summary>One line in the list of controllers. Pad is the last one seen while Connected is false.</summary>
/// <param name="Plays">False when the mode has no place left for this controller.</param>
/// <param name="Pressed">A button is down right now.</param>
/// <param name="Input">What is pressed, a few times behind the engine: for drawings.</param>
public sealed record PlayerStatus(int Number, PadInfo Pad, bool Connected, bool Plays, int? Battery = null, bool Charging = false, bool Pressed = false, OutputMode Mode = OutputMode.Xbox, PadState Input = default);
