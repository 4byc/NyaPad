namespace NyaPad.Core;

/// <summary>Decides when to interrupt the user: once each time the engine stops by itself.</summary>
public sealed class EngineAlert
{
    EngineState last = EngineState.Stopped;

    /// <summary>The text to show now, or null.</summary>
    public string? Next(EngineStatus s)
    {
        if (s.State == last) return null;
        last = s.State;
        return s switch
        {
            { State: EngineState.DriverMissing } => L.T($"{s.MissingDriver} isn't installed, so your controller can't be used yet. Click to see more.", $"{s.MissingDriver} belum terpasang, jadi controllermu belum terbaca. Klik untuk melihat."),
            { State: EngineState.Failed, RestoreFailed: true } => L.T("NyaPad stopped, and your controller may still be hidden. Click to see more.", "NyaPad berhenti, dan controllermu mungkin masih tersembunyi. Klik untuk melihat."),
            { State: EngineState.Failed } => L.T("NyaPad stopped because of a problem. Click to see more.", "NyaPad berhenti karena ada masalah. Klik untuk melihat."),
            _ => null,
        };
    }
}
