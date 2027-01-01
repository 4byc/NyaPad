using NyaPad.Core;

namespace NyaPad.App;

static class StatusText
{
    public const string RestoreHelp = "Tutup HidHide Configuration Client kalau sedang terbuka, lalu buka Pengaturan dan klik Pulihkan controller.";

    public static string Headline(EngineStatus s) => s switch
    {
        { State: EngineState.DriverMissing } => $"{s.MissingDriver} belum terpasang",
        { State: EngineState.Failed } => "Berhenti karena error",
        { State: EngineState.Starting } => "Menyiapkan",
        { State: EngineState.Stopped } => "Berhenti",
        { Pad: not null } => "Controller tersambung",
        { WaitingForReturn: true } => "Controller terputus",
        _ => "Menunggu controller",
    };

    public static string Detail(EngineStatus s) => s switch
    {
        { State: EngineState.DriverMissing } => "NyaPad butuh driver ini supaya controllermu terbaca di game.",
        { State: EngineState.Failed, RestoreFailed: true } => RestoreHelp,
        { State: EngineState.Failed } => "Tutup HidHide Configuration Client kalau sedang terbuka, lalu klik Coba lagi. Rinciannya ada di log (Pengaturan).",
        { State: EngineState.Starting } => "Sebentar ya.",
        { State: EngineState.Stopped } => "Controllermu sedang tidak diatur oleh NyaPad.",
        { Pad: { } pad } => string.Join(" · ", new[] { "DualShock 4", pad.IsBluetooth ? "Bluetooth" : "USB", s.Battery is { } b ? $"Baterai {b}%" : null }.OfType<string>()),
        { WaitingForReturn: true } => "Sambungkan lagi dalam 1 menit, gamenya tidak akan sadar.",
        _ => "Colok lewat USB, atau tekan tombol PS kalau sudah pernah disambungkan lewat Bluetooth.",
    };
}
