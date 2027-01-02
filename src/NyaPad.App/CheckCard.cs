using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using NyaPad.Core;

namespace NyaPad.App;

/// <summary>"Controller check" on the controls page: the delay, and a test for stick drift.</summary>
sealed class CheckCard
{
    readonly TextBlock delay = Value(), left = Value(), right = Value();
    readonly TextBlock hint = Ui.T("", fg: Theme.Accent2, top: 8);
    readonly Button test, apply;
    readonly Stopwatch clock = Stopwatch.StartNew();
    (StickDrift Left, StickDrift Right)? drift;
    bool applied;

    public FrameworkElement View { get; }

    /// <param name="setDeadZones">Left and right; null leaves a stick as it is.</param>
    public CheckCard(Action<int?, int?> setDeadZones)
    {
        test = Ui.Button("", () => (drift, applied) = (Testing ? null : (new StickDrift(), new StickDrift()), false));
        apply = Ui.Button("", () =>
        {
            if (drift is not { } d) return;
            setDeadZones(d.Left.DeadZone, d.Right.DeadZone);
            applied = true;
        }, primary: true);
        View = Ui.Card(Ui.Stack(
            Ui.Heading(L.T("Controller check", "Cek controller")),
            Ui.Row(L.T("Delay", "Jeda"), delay),
            Ui.Row(L.T("Left stick", "Stik kiri"), left),
            Ui.Row(L.T("Right stick", "Stik kanan"), right),
            hint,
            Ui.Buttons(test, apply),
            Ui.T(L.T("Delay is the time NyaPad needs after reading the controller, which it does about every 2 ms. Bluetooth or USB adds its own.", "Jeda adalah waktu yang dibutuhkan NyaPad setelah membaca controller, kira-kira tiap 2 ms. Bluetooth atau USB punya jedanya sendiri."), 13, Theme.Muted, top: 10)));
    }

    /// <summary>Shows these measurements; for the pictures.</summary>
    public void Use(StickDrift left, StickDrift right) => (drift, applied) = ((left, right), false);

    uint? tested; // the controller the results are about

    bool Testing => drift is { } d && !(d.Left.Done && d.Right.Done);

    public void Show(EngineStatus s)
    {
        if (s.Pad is { } pad && pad.Id != tested)
        {
            if (tested != null) (drift, applied) = (null, false); // what was measured is about the other one
            tested = pad.Id;
        }
        if (s.Pad == null && Testing) drift = null; // a lost controller looks like a stick at rest
        if (drift is { } d)
        {
            d.Left.Add(s.Input.LeftX, s.Input.LeftY, clock.Elapsed);
            d.Right.Add(s.Input.RightX, s.Input.RightY, clock.Elapsed);
        }

        delay.Text = s.Output == OutputMode.Native ? L.T("None, games use the controller directly", "Tidak ada, game memakai controller langsung")
            : s.MaxDelayMs == 0
            ? L.T("Press something to measure", "Tekan sesuatu untuk mengukur")
            : L.T($"{Number(s.DelayMs, "0.00")} ms average, {Number(s.MaxDelayMs, "0.0")} ms highest", $"Rata-rata {Number(s.DelayMs, "0.00")} ms, tertinggi {Number(s.MaxDelayMs, "0.0")} ms");
        (left.Text, left.Foreground) = Result(drift?.Left);
        (right.Text, right.Foreground) = Result(drift?.Right);

        hint.Text = Testing ? L.T("Push each stick to the edge, then let go and wait a moment. Three times each.", "Dorong tiap stik sampai ujung, lepas, lalu tunggu sebentar. Masing-masing tiga kali.")
            : applied ? L.T("Dead zone set. You can change it under Sticks.", "Deadzone sudah dipasang. Bisa diubah di Stik.")
            : "";
        hint.Show(hint.Text != "");
        test.Content = Testing ? L.T("Cancel", "Batal") : L.T("Test drift", "Tes drift");
        test.IsEnabled = s.Pad != null;
        test.Opacity = test.IsEnabled ? 1 : 0.45;

        var zones = Testing || applied || drift is not { } done ? [] : new[] { done.Left.DeadZone, done.Right.DeadZone }.OfType<int>().ToArray();
        apply.Show(zones.Length > 0);
        if (zones.Length > 0)
        {
            var zone = string.Join(" / ", zones.Select(z => $"{z}%"));
            apply.Content = L.T($"Use dead zone {zone}", $"Pakai deadzone {zone}");
        }
    }

    static (string, System.Windows.Media.Brush) Result(StickDrift? d)
    {
        if (d == null) return (L.T("Not tested yet", "Belum dites"), Theme.Muted);
        if (!d.Done) return (L.T($"{d.Releases} of {StickDrift.Needed}", $"{d.Releases} dari {StickDrift.Needed}"), Theme.Text);
        var rest = Number(d.Rest, "0.0");
        var (word, color) = d.Level switch
        {
            DriftLevel.None => (L.T("no drift", "tidak ada drift"), Theme.Ok),
            DriftLevel.Light => (L.T("light drift", "drift ringan"), Theme.Warn),
            _ => (L.T("strong drift", "drift parah"), Theme.Bad),
        };
        return (L.T($"Rests {rest}% from the center, {word}", $"Diam {rest}% dari tengah, {word}"), color);
    }

    static string Number(double value, string format) => value.ToString(format, CultureInfo.GetCultureInfo(L.Code == "id" ? "id-ID" : "en-US"));

    static TextBlock Value()
    {
        var t = Ui.T("");
        t.VerticalAlignment = VerticalAlignment.Center;
        return t;
    }
}
