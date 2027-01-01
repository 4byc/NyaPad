using System.Windows;
using System.Windows.Controls;
using NyaPad.Core;

namespace NyaPad.App;

/// <summary>First-run setup. One step at a time; a step that is already fine is skipped.</summary>
sealed class SetupPage : IPage
{
    readonly ContentControl body = new() { Focusable = false };
    readonly Action checkAgain;
    readonly Action<bool> done; // true: go to the home page
    bool accepted, passed;
    ButtonTest test = new();
    (SetupStep, string)? shown;
    PadView? pad;
    TextBlock? missing;

    public FrameworkElement View { get; }

    public SetupPage(Action checkAgain, Action<bool> done)
    {
        (this.checkAgain, this.done) = (checkAgain, done);
        View = Ui.Stack(Ui.Title("Setup"), body);
    }

    public void Restart()
    {
        (accepted, passed, test, shown) = (false, false, new ButtonTest(), null);
    }

    public void Show(EngineStatus s)
    {
        var step = SetupFlow.Next(s, accepted, passed);
        if (step == SetupStep.Test)
        {
            test.Add(s.Input);
            if (test.Passed)
            {
                passed = true;
                step = SetupStep.Done;
            }
        }

        // Build a step once, and again only when something it mentions changed
        var key = (step, step switch
        {
            SetupStep.Driver => $"{s.State} {s.MissingDriver} {s.RestoreFailed}",
            SetupStep.Controller => s.Problem ?? "",
            SetupStep.Conflicts => string.Join("|", s.Conflicts),
            _ => "",
        });
        if (key != shown)
        {
            shown = key;
            (pad, missing) = (null, null);
            body.Content = step switch
            {
                SetupStep.Driver => DriverStep(s),
                SetupStep.Controller => ControllerStep(s),
                SetupStep.Conflicts => ConflictStep(s),
                SetupStep.Test => TestStep(),
                _ => DoneStep(),
            };
            if (step == SetupStep.Done) done(false);
        }
        pad?.Show(s.Input, s.Light);
        if (missing != null) missing.Text = L.T("Still to do: ", "Belum: ") + string.Join("   ", test.Missing);
    }

    UIElement DriverStep(EngineStatus s)
    {
        if (s.State == EngineState.Starting) return Step(1, L.T("Checking drivers…", "Mengecek driver…"), []);
        if (s.MissingDriver is not { } driver)
            return Step(1, L.T("NyaPad can't run yet", "NyaPad belum bisa jalan"),
                [Ui.T(StatusText.Detail(s), top: 6), Ui.Buttons(Ui.Button(L.T("Try again", "Coba lagi"), checkAgain, primary: true))]);

        var (use, url) = driver == Driver.HidHide
            ? (L.T("hide the real controller, so presses don't count twice", "menyembunyikan controller asli, supaya tombol tidak terbaca dobel"), "https://github.com/nefarius/HidHide/releases/latest")
            : (L.T("create the Xbox controller that games see", "membuat controller Xbox yang dibaca game"), "https://github.com/nefarius/ViGEmBus/releases/latest");
        return Step(1, L.T($"Install {driver}", $"Pasang {driver}"),
        [
            Ui.T(L.T($"NyaPad uses this free driver to {use}.", $"Driver gratis ini dipakai untuk {use}."), top: 6),
            Ui.T(L.T("On the download page, get the .exe file and install it. If it asks for a restart, restart the PC first.", "Di halaman unduhan, ambil file .exe lalu pasang. Kalau diminta restart, restart dulu PC-nya."), fg: Theme.Muted, top: 6),
            Ui.Buttons(Ui.Button(L.T("Open download page", "Buka halaman unduhan"), () => Shell.Open(url), primary: true), Ui.Button(L.T("Check again", "Cek lagi"), checkAgain)),
        ]);
    }

    static UIElement ControllerStep(EngineStatus s)
    {
        List<UIElement> parts =
        [
            Ui.T(L.T("Plug in the DualShock 4 or DualSense with a USB cable and it's ready.", "Colok DualShock 4 atau DualSense pakai kabel USB, langsung terbaca."), top: 6),
            Ui.T(L.T("Prefer Bluetooth? Hold SHARE (CREATE on a DualSense) and PS together until the light flashes fast, then add the \"Wireless Controller\" in Bluetooth settings.", "Mau lewat Bluetooth? Tahan SHARE (CREATE di DualSense) dan PS bersamaan sampai lampunya berkedip cepat, lalu tambahkan \"Wireless Controller\" di pengaturan Bluetooth."), top: 6),
            Ui.Buttons(Ui.Button(L.T("Open Bluetooth settings", "Buka pengaturan Bluetooth"), () => Shell.Open("ms-settings:bluetooth"))),
        ];
        if (s.Problem is { } problem) parts.Insert(0, Ui.T(problem, fg: Theme.Warn, top: 6));
        return Step(2, L.T("Connect your controller", "Sambungkan controllermu"), parts);
    }

    UIElement ConflictStep(EngineStatus s)
    {
        List<UIElement> parts = [.. s.Conflicts.Select(c => Ui.T(c == ConflictCheck.Steam
            ? L.T("Steam is running. That's usually fine. If presses count twice in a Steam game, open the game's Properties, then Controller, and choose Disable Steam Input.", "Steam sedang jalan. Ini biasanya aman. Kalau nanti tombol terbaca dobel di game Steam, buka Properties gamenya, lalu Controller, dan pilih Disable Steam Input.")
            : HomePage.Conflict(c), top: 8))];
        parts.Add(Ui.Buttons(Ui.Button(L.T("Continue", "Lanjut saja"), () => accepted = true, primary: true)));
        return Step(3, L.T("Other programs that read controllers", "Program lain yang membaca controller"), parts);
    }

    UIElement TestStep()
    {
        pad = new PadView { Margin = new Thickness(0, 12, 0, 0), MaxHeight = 250, HorizontalAlignment = HorizontalAlignment.Center };
        missing = Ui.T("", 15, Theme.Accent2, bold: true, top: 10);
        return Step(4, L.T("Try the buttons", "Coba tombolnya"),
            [Ui.T(L.T("Press ✕ ○ ◻ △ and move both sticks.", "Tekan ✕ ○ ◻ △ dan gerakkan kedua stik."), top: 6), missing, pad, Ui.Buttons(Ui.Button(L.T("Skip", "Lewati"), () => passed = true))]);
    }

    UIElement DoneStep() => Ui.Card(Ui.Stack(
        Left(NyaView.Face(Mood.Happy, 84)),
        Ui.T(L.T("All set! Have fun. Nya~", "Beres! Selamat main. Nya~"), 18, bold: true, top: 10),
        Ui.T(L.T("You can close this window. NyaPad keeps running in the small icon near the clock.", "Jendela ini boleh ditutup. NyaPad tetap jalan di ikon kecil dekat jam."), fg: Theme.Muted, top: 4),
        Ui.Buttons(Ui.Button(L.T("Go to Home", "Ke halaman Utama"), () => done(true), primary: true))));

    static UIElement Step(int number, string title, IEnumerable<UIElement> parts) =>
        Ui.Card(Ui.Stack([Ui.T(L.T($"Step {number} of 4", $"Langkah {number} dari 4"), 12.5, Theme.Accent2, bold: true), Ui.T(title, 18, bold: true, top: 2), .. parts]));

    static FrameworkElement Left(FrameworkElement e)
    {
        e.HorizontalAlignment = HorizontalAlignment.Left;
        return e;
    }
}
