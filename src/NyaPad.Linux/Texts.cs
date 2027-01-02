using NyaPad.Core;

namespace NyaPad.Linux;

static class Texts
{
    /// <summary>Tells games made with SDL, and Windows games in Proton, to leave the real controllers alone.</summary>
    public const string SteamOption = "SDL_GAMECONTROLLER_IGNORE_DEVICES=0x054c/0x05c4,0x054c/0x09cc,0x054c/0x0ba0,0x054c/0x0ce6,0x054c/0x0df2 %command%";

    public static string Headline(EngineStatus s) => s switch
    {
        { State: EngineState.DriverMissing } => L.T("One permission is missing", "Kurang satu izin"),
        { State: EngineState.Failed } => L.T("Stopped by an error", "Berhenti karena error"),
        { State: EngineState.Starting } => L.T("Starting", "Menyiapkan"),
        { State: EngineState.Stopped } => L.T("Stopped", "Berhenti"),
        { Pad: { } pad } => L.T($"{pad.Name} connected", $"{pad.Name} tersambung"),
        { WaitingForReturn: true } => L.T("Controller disconnected", "Controller terputus"),
        _ => L.T("Waiting for a controller", "Menunggu controller"),
    };

    public static string Detail(EngineStatus s) => s switch
    {
        { State: EngineState.DriverMissing } => L.T("Linux has to allow NyaPad to make a virtual controller. You do this once.", "Linux harus mengizinkan NyaPad membuat controller virtual. Cukup sekali saja."),
        { State: EngineState.Failed } => L.T("Your controller works as usual again. Details are in the log.", "Controllermu sudah normal lagi. Rinciannya ada di log."),
        { State: not EngineState.Running } => NyaMood.Say(s),
        { Problem: { } problem } => problem,
        { Pad: { } pad } => string.Join(" · ", new[] { pad.IsBluetooth ? "Bluetooth" : pad.MaybeDongle ? "Dongle" : "USB", s.Players.Count(p => p.Connected) is > 1 and var n ? L.T($"{n} controllers, this is the first", $"{n} controller, ini yang pertama") : null, NyaMood.Say(s) }.OfType<string>()),
        { WaitingForReturn: true } => L.T("Connect it again within a minute and the game won't notice.", "Sambungkan lagi dalam 1 menit, gamenya tidak akan sadar."),
        _ => L.T("Plug in a DualShock 4 or DualSense with USB, or connect it in your system's Bluetooth settings.", "Colok DualShock 4 atau DualSense lewat USB, atau sambungkan di pengaturan Bluetooth sistemmu."),
    };

    // In words: not every distro has a font with the symbols
    public static string Name(PadInput i) => i switch
    {
        PadInput.Cross => L.T("Cross", "Silang"),
        PadInput.Circle => L.T("Circle", "Lingkaran"),
        PadInput.Square => L.T("Square", "Kotak"),
        PadInput.Triangle => L.T("Triangle", "Segitiga"),
        PadInput.L3 => L.T("L3 (stick click)", "L3 (klik stik)"),
        PadInput.R3 => L.T("R3 (stick click)", "R3 (klik stik)"),
        PadInput.Share => "Share / Create",
        PadInput.Up => L.T("D-pad up", "D-pad atas"),
        PadInput.Down => L.T("D-pad down", "D-pad bawah"),
        PadInput.Left => L.T("D-pad left", "D-pad kiri"),
        PadInput.Right => L.T("D-pad right", "D-pad kanan"),
        _ => i.ToString(),
    };

    /// <summary>What it is on an Xbox controller, which is what games see.</summary>
    public static string Xbox(PadInput i) => i switch
    {
        PadInput.Cross => "A", PadInput.Circle => "B", PadInput.Square => "X", PadInput.Triangle => "Y",
        PadInput.L1 => "LB", PadInput.R1 => "RB", PadInput.L2 => "LT", PadInput.R2 => "RT",
        PadInput.L3 => L.T("LS (stick click)", "LS (klik stik)"), PadInput.R3 => L.T("RS (stick click)", "RS (klik stik)"),
        PadInput.Share => "View", PadInput.Options => "Menu", PadInput.PS => "Xbox",
        _ => Name(i),
    };
}
