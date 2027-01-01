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
        { State: EngineState.DriverMissing } => $"Nya!! {s.MissingDriver} belum ada. Yuk pasang dulu.",
        { State: EngineState.Failed, RestoreFailed: true } => "Nya!! Aku macet, dan controllermu mungkin masih tersembunyi.",
        { State: EngineState.Failed } => "Nya!! Ada yang macet. Controllermu sudah kukembalikan.",
        _ when s.Rivals.Any() => "Hmm, ada program lain yang ikut pegang controller.",
        { Problem: not null } => "Hmm, ada yang perlu kamu lihat.",
        { Battery: <= LowBattery } => $"Baterainya tinggal {s.Battery}%. Colok dulu, yuk.",
        { Pad: not null } => "Siap main! Nya~",
        { State: EngineState.Starting } => "Sebentar, aku siap-siap dulu…",
        { WaitingForReturn: true } => "Eh, controllernya ke mana? Aku tunggu sebentar.",
        { State: EngineState.Stopped } => "Aku lagi istirahat.",
        _ => "Mana controllernya? Aku tunggu di sini.",
    };
}
