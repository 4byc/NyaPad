using NyaPad.Core;

namespace NyaPad.App;

static class StatusText
{
    public static string RestoreHelp => L.T("Close HidHide Configuration Client if it's open, then open Settings and click Restore controller.", "Tutup HidHide Configuration Client kalau sedang terbuka, lalu buka Pengaturan dan klik Pulihkan controller.");

    public static string Link(PadInfo pad) => pad.IsBluetooth ? "Bluetooth" : pad.MaybeDongle ? L.T("Dongle or USB cable", "Dongle atau kabel USB") : "USB";

    /// <summary>Whether it has a touchpad, for controllers where that isn't plain. Xbox mode never tells, so it says nothing about the gamepad itself.</summary>
    public static string? Touchpad(PadInfo pad) => PadView.KindOf(pad) switch
    {
        PadKind.Other => pad.HasTouchpad ? "Touchpad" : L.T("No touchpad", "Tanpa touchpad"),
        PadKind.Xbox => L.T("Touchpad not available in this mode", "Touchpad tidak terbaca di mode ini"),
        _ => null,
    };

    public static string Output(EngineStatus s) => s.Players.Select(p => p.Mode).Distinct().Count() > 1 ? L.T("Every player has an own mode", "Mode tiap pemain beda-beda") : Output(s.Players.Count > 0 ? s.Players[0].Mode : s.Output);

    public static string Output(OutputMode mode) => mode switch
    {
        OutputMode.PlayStation => L.T("Games see it as a PlayStation controller", "Terbaca di game sebagai controller PlayStation"),
        OutputMode.Native => L.T("Games use it directly (Original mode)", "Dipakai langsung oleh game (mode Asli)"),
        _ => L.T("Games see it as an Xbox controller", "Terbaca di game sebagai controller Xbox"),
    };

    public static string Headline(EngineStatus s) => s switch
    {
        { State: EngineState.DriverMissing } => L.T($"{s.MissingDriver} isn't installed", $"{s.MissingDriver} belum terpasang"),
        { State: EngineState.Failed } => L.T("Stopped by an error", "Berhenti karena error"),
        { State: EngineState.Starting } => L.T("Starting", "Menyiapkan"),
        { State: EngineState.Stopped } => L.T("Stopped", "Berhenti"),
        { Pad: not null } => L.T("Controller connected", "Controller tersambung"),
        { WaitingForReturn: true } => L.T("Controller disconnected", "Controller terputus"),
        _ => L.T("Waiting for a controller", "Menunggu controller"),
    };

    /// <summary>When an unused controller is switched off, or null.</summary>
    public static string? Idle(EngineStatus s) => s.IdleLeft switch
    {
        null => null,
        { TotalMinutes: <= 1 } left => L.T($"Turns off in {Math.Ceiling(left.TotalSeconds):0} s", $"Mati dalam {Math.Ceiling(left.TotalSeconds):0} dtk"),
        { } left => L.T($"Turns off in {Math.Ceiling(left.TotalMinutes):0} min", $"Mati dalam {Math.Ceiling(left.TotalMinutes):0} mnt"),
    };

    public static string Detail(EngineStatus s) => s switch
    {
        { State: EngineState.DriverMissing } => L.T("NyaPad needs this driver so games can use your controller.", "NyaPad butuh driver ini supaya controllermu terbaca di game."),
        { State: EngineState.Failed, RestoreFailed: true } => RestoreHelp,
        { State: EngineState.Failed } => L.T("Close HidHide Configuration Client if it's open, then click Try again. Details are in the log (Settings).", "Tutup HidHide Configuration Client kalau sedang terbuka, lalu klik Coba lagi. Rinciannya ada di log (Pengaturan)."),
        { State: EngineState.Starting } => L.T("Just a moment.", "Sebentar ya."),
        { State: EngineState.Stopped } => L.T("NyaPad isn't handling your controller right now.", "Controllermu sedang tidak diatur oleh NyaPad."),
        { Pad: { } pad } => string.Join(" · ", new[] { pad.Name, Link(pad), s.Battery is { } b ? L.T($"Battery {b}%", $"Baterai {b}%") : null, Idle(s) }.OfType<string>()),
        { WaitingForReturn: true } => L.T("Reconnect within a minute and the game won't notice.", "Sambungkan lagi dalam 1 menit, gamenya tidak akan sadar."),
        _ => L.T("Plug it in with USB, or press the PS button if it was paired over Bluetooth before. Gamepad with its own dongle: plug the dongle in, turn the gamepad on, and allow other brands in Settings.", "Colok lewat USB, atau tekan tombol PS kalau sudah pernah disambungkan lewat Bluetooth. Gamepad dengan dongle sendiri: colok dongle-nya, nyalakan gamepadnya, lalu izinkan merek lain di Pengaturan."),
    };
}
