using System.Windows;
using System.Windows.Controls;
using NyaPad.Core;

namespace NyaPad.App;

/// <summary>How the triggers feel: real on a DualSense, imitated with rumble on others.</summary>
sealed class TriggerCard
{
    public static string Name(TriggerMode mode) => Modes.First(m => m.Mode == mode).Name;

    static (string Name, TriggerMode Mode)[] Modes =>
        [(L.T("Normal", "Normal"), TriggerMode.Normal), (L.T("Heavy", "Berat"), TriggerMode.Heavy), (L.T("Gun", "Pelatuk"), TriggerMode.Gun), (L.T("Vibration", "Bergetar"), TriggerMode.Vibration)];

    readonly RadioButton[] left, right;
    readonly Slider strength = Ui.Bar(L.T("Trigger strength", "Kekuatan trigger"), 100, 5);
    readonly TextBlock strengthText = Ui.T("", fg: Theme.Muted);
    readonly DockPanel strengthRow, leftRow, rightRow;
    readonly TextBlock title = Ui.T("", 15, bold: true), about = Ui.T("", 13, Theme.Muted, top: 2);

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
        leftRow = Ui.Row("L2", new Choices(left), width: 34);
        rightRow = Ui.Row("R2", new Choices(right), width: 34);
        View = Ui.Card(Ui.Stack(
            title,
            about,
            leftRow,
            rightRow,
            strengthRow));
    }

    /// <summary>The names of the triggers on this controller.</summary>
    public void Name(bool xbox)
    {
        foreach (var (row, buttons, ps, other) in new[] { (leftRow, left, "L2", "LT"), (rightRow, right, "R2", "RT") })
        {
            var text = xbox ? other : ps;
            ((TextBlock)row.Children[0]).Text = text;
            foreach (var (b, m) in buttons.Zip(Modes)) System.Windows.Automation.AutomationProperties.SetName(b, $"{text} {m.Name}");
        }
    }

    /// <summary>Whether the controller has adaptive triggers itself.</summary>
    public void Has(bool adaptive, TriggerSettings t)
    {
        title.Text = adaptive ? L.T("Adaptive triggers", "Adaptive trigger") : L.T("Trigger effects", "Efek trigger");
        about.Text = adaptive
            ? L.T("The feel is always the same; games can't change it here. For a game's own effects use Original mode with USB. Controllers without adaptive triggers imitate it with rumble.", "Rasanya selalu sama, game tidak bisa mengubahnya di sini. Untuk efek dari gamenya sendiri, pakai mode Asli dengan USB. Controller tanpa adaptive trigger menirunya dengan getaran.")
            : L.T("Imitated with rumble, so you feel it in the grips. It comes from NyaPad and not from the game: gun kicks on every pull, vibration lasts while you hold.", "Ditiru dengan getaran, jadi terasa di pegangan. Efeknya dari NyaPad, bukan dari game: Pelatuk menghentak tiap ditarik, Bergetar selama ditahan.")
              + (TriggerMode.Heavy == t.Left || TriggerMode.Heavy == t.Right ? L.T(" Heavy only works on a DualSense.", " Berat hanya bekerja di DualSense.") : "");
        // Chosen for a DualSense with the same profile, it stays visible
        left[(int)TriggerMode.Heavy].Show(adaptive || t.Left == TriggerMode.Heavy);
        right[(int)TriggerMode.Heavy].Show(adaptive || t.Right == TriggerMode.Heavy);
    }

    public void Fill(TriggerSettings t)
    {
        foreach (var (button, m) in left.Zip(Modes)) button.IsChecked = m.Mode == t.Left;
        foreach (var (button, m) in right.Zip(Modes)) button.IsChecked = m.Mode == t.Right;
        (strength.Value, strengthText.Text) = (t.Strength, $"{t.Strength}%");
        strengthRow.Show((t.Left, t.Right) != (TriggerMode.Normal, TriggerMode.Normal));
    }
}
