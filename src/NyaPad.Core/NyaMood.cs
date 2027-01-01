namespace NyaPad.Core;

public enum Mood { Happy, Worried, Panic, Unsure, Busy }

/// <summary>How Nya looks and what Nya says for an engine status.</summary>
public static class NyaMood
{
    public const int LowBattery = 15;

    public static Mood For(EngineStatus s) => s switch
    {
        { State: EngineState.DriverMissing or EngineState.Failed } => Mood.Panic,
        _ when s.Rivals.Any() => Mood.Worried,
        { Problem: not null } or { Battery: <= LowBattery } => Mood.Worried,
        { Pad: not null } => Mood.Happy,
        { State: EngineState.Starting } => Mood.Busy,
        _ => Mood.Unsure,
    };

    public static string Say(EngineStatus s) => s switch
    {
        { State: EngineState.DriverMissing } => L.T($"Nya!! {s.MissingDriver} is missing. Let's install it.", $"Nya!! {s.MissingDriver} belum ada. Yuk pasang dulu."),
        { State: EngineState.Failed, RestoreFailed: true } => L.T("Nya!! I got stuck, and your controller may still be hidden.", "Nya!! Aku macet, dan controllermu mungkin masih tersembunyi."),
        { State: EngineState.Failed } => L.T("Nya!! Something got stuck. I gave your controller back.", "Nya!! Ada yang macet. Controllermu sudah kukembalikan."),
        _ when s.Rivals.Any() => L.T("Hmm, another program is holding the controller too.", "Hmm, ada program lain yang ikut pegang controller."),
        { Problem: not null } => L.T("Hmm, there's something you should see.", "Hmm, ada yang perlu kamu lihat."),
        { Battery: <= LowBattery } => L.T($"Only {s.Battery}% battery left. Time to plug in.", $"Baterainya tinggal {s.Battery}%. Colok dulu, yuk."),
        { Pad: not null } => L.T("Ready to play! Nya~", "Siap main! Nya~"),
        { State: EngineState.Starting } => L.T("One moment, getting ready…", "Sebentar, aku siap-siap dulu…"),
        { WaitingForReturn: true } => L.T("Huh, where did the controller go? I'll wait a bit.", "Eh, controllernya ke mana? Aku tunggu sebentar."),
        { State: EngineState.Stopped } => L.T("I'm taking a break.", "Aku lagi istirahat."),
        _ => L.T("Where's the controller? I'll wait here.", "Mana controllernya? Aku tunggu di sini."),
    };
}
