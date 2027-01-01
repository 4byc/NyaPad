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
            SetupStep.Driver => $"{s.State} {s.MissingDriver} {s.Error}",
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
        pad?.Show(s.Input);
        if (missing != null) missing.Text = "Belum: " + string.Join("   ", test.Missing);
    }

    UIElement DriverStep(EngineStatus s)
    {
        if (s.State == EngineState.Starting) return Step(1, "Mengecek driver…", []);
        if (s.MissingDriver is not { } driver)
            return Step(1, "NyaPad belum bisa jalan",
                [Ui.T(s.Error ?? "Mesinnya sedang berhenti.", top: 6), Ui.Buttons(Ui.Button("Coba lagi", checkAgain, primary: true))]);

        var (use, url) = driver == Driver.HidHide
            ? ("menyembunyikan controller asli, supaya tombol tidak terbaca dobel", "https://github.com/nefarius/HidHide/releases/latest")
            : ("membuat controller Xbox yang dibaca game", "https://github.com/nefarius/ViGEmBus/releases/latest");
        return Step(1, $"Pasang {driver}",
        [
            Ui.T($"Driver gratis ini dipakai untuk {use}.", top: 6),
            Ui.T("Di halaman unduhan, ambil file .exe lalu pasang. Kalau diminta restart, restart dulu PC-nya.", fg: Theme.Muted, top: 6),
            Ui.Buttons(Ui.Button("Buka halaman unduhan", () => Shell.Open(url), primary: true), Ui.Button("Cek lagi", checkAgain)),
        ]);
    }

    static UIElement ControllerStep(EngineStatus s)
    {
        List<UIElement> parts =
        [
            Ui.T("Colok DualShock 4 pakai kabel USB, langsung terbaca.", top: 6),
            Ui.T("Mau lewat Bluetooth? Tahan SHARE dan PS bersamaan sampai lampunya berkedip cepat, lalu tambahkan \"Wireless Controller\" di pengaturan Bluetooth.", top: 6),
            Ui.Buttons(Ui.Button("Buka pengaturan Bluetooth", () => Shell.Open("ms-settings:bluetooth"))),
        ];
        if (s.Problem is { } problem) parts.Insert(0, Ui.T(problem, fg: Theme.Warn, top: 6));
        return Step(2, "Sambungkan controllermu", parts);
    }

    UIElement ConflictStep(EngineStatus s)
    {
        List<UIElement> parts = [.. s.Conflicts.Select(c => Ui.T(c == ConflictCheck.Steam
            ? "Steam sedang jalan. Ini biasanya aman. Kalau nanti tombol terbaca dobel di game Steam, buka Properties gamenya, lalu Controller, dan pilih Disable Steam Input."
            : HomePage.Conflict(c), top: 8))];
        parts.Add(Ui.Buttons(Ui.Button("Lanjut saja", () => accepted = true, primary: true)));
        return Step(3, "Program lain yang membaca controller", parts);
    }

    UIElement TestStep()
    {
        pad = new PadView { Margin = new Thickness(0, 12, 0, 0), MaxHeight = 250, HorizontalAlignment = HorizontalAlignment.Center };
        missing = Ui.T("", 15, Theme.Accent2, bold: true, top: 10);
        return Step(4, "Coba tombolnya",
            [Ui.T("Tekan ✕ ○ □ △ dan gerakkan kedua stik.", top: 6), missing, pad, Ui.Buttons(Ui.Button("Lewati", () => passed = true))]);
    }

    UIElement DoneStep() => Ui.Card(Ui.Stack(
        Left(NyaView.Face(Mood.Happy, 84)),
        Ui.T("Beres! Selamat main. Nya~", 18, bold: true, top: 10),
        Ui.T("Jendela ini boleh ditutup. NyaPad tetap jalan di ikon kecil dekat jam.", fg: Theme.Muted, top: 4),
        Ui.Buttons(Ui.Button("Ke halaman Utama", () => done(true), primary: true))));

    static UIElement Step(int number, string title, IEnumerable<UIElement> parts) =>
        Ui.Card(Ui.Stack([Ui.T($"Langkah {number} dari 4", 12.5, Theme.Accent2, bold: true), Ui.T(title, 18, bold: true, top: 2), .. parts]));

    static FrameworkElement Left(FrameworkElement e)
    {
        e.HorizontalAlignment = HorizontalAlignment.Left;
        return e;
    }
}
