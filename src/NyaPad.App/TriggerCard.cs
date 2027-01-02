using System.Windows;
using System.Windows.Controls;
using NyaPad.Core;

namespace NyaPad.App;

/// <summary>How the triggers of a DualSense push back.</summary>
sealed class TriggerCard
{
    public static string Name(TriggerMode mode) => Modes.First(m => m.Mode == mode).Name;

    static (string Name, TriggerMode Mode)[] Modes =>
        [(L.T("Normal", "Normal"), TriggerMode.Normal), (L.T("Heavy", "Berat"), TriggerMode.Heavy), (L.T("Gun", "Pelatuk"), TriggerMode.Gun), (L.T("Vibration", "Bergetar"), TriggerMode.Vibration)];

    readonly RadioButton[] left, right;
    readonly Slider strength = Ui.Bar(L.T("Trigger strength", "Kekuatan trigger"), 100, 5);
    readonly TextBlock strengthText = Ui.T("", fg: Theme.Muted);
    readonly DockPanel strengthRow;

    public FrameworkElement View { get; }

    public TriggerCard(Action<Func<Profile, Profile>> set)
    {
        void Set(Func<TriggerSettings, TriggerSettings> change) => set(p => p with { Triggers = change(p.Triggers) });
        RadioButton[] Choices(string side, Func<TriggerSettings, TriggerMode, TriggerSettings> with) => [.. Modes.Select(m =>
        {
            var b = Ui.Radio("Choice", "trigger" + side, $"{side} {m.Name}", () => Set(t => with(t, m.Mode)));
            b.Content = m.Name;
            return b;
        })];
        left = Choices("L2", (t, m) => t with { Left = m });
        right = Choices("R2", (t, m) => t with { Right = m });
        strength.Minimum = 5;
        strength.ValueChanged += (_, _) => Set(t => t with { Strength = (int)Math.Round(strength.Value) });
        strengthRow = Ui.Row(L.T("Strength", "Kekuatan"), strength, strengthText);
        View = Ui.Card(Ui.Stack(
            Ui.T(L.T("Adaptive triggers", "Adaptive trigger"), 15, bold: true),
            Ui.T(L.T("DualSense only. The feel is always the same; games can't change it here. For a game's own effects use Original mode with USB.", "Khusus DualSense. Rasanya selalu sama, game tidak bisa mengubahnya di sini. Untuk efek dari gamenya sendiri, pakai mode Asli dengan USB."), 12.5, Theme.Muted, top: 2),
            Ui.Row("L2", Ui.Wrap(left)),
            Ui.Row("R2", Ui.Wrap(right)),
            strengthRow));
    }

    public void Fill(TriggerSettings t)
    {
        foreach (var (button, m) in left.Zip(Modes)) button.IsChecked = m.Mode == t.Left;
        foreach (var (button, m) in right.Zip(Modes)) button.IsChecked = m.Mode == t.Right;
        (strength.Value, strengthText.Text) = (t.Strength, $"{t.Strength}%");
        strengthRow.Show((t.Left, t.Right) != (TriggerMode.Normal, TriggerMode.Normal));
    }
}
