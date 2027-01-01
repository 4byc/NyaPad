using System.Windows;
using System.Windows.Controls;
using NyaPad.Core;

namespace NyaPad.App;

/// <summary>"Games see" on the controls page: Xbox, PlayStation, or the controller itself.</summary>
sealed class OutputCard
{
    static (string Name, OutputMode Mode, string About)[] Modes =>
    [
        ("Xbox", OutputMode.Xbox, L.T("Works in almost every game. Best choice for most.", "Jalan di hampir semua game. Paling aman untuk kebanyakan game.")),
        ("PlayStation", OutputMode.PlayStation, L.T("For games with PlayStation support, so they can show ✕ ○ ◻ △. Older games may not see it.", "Untuk game yang mendukung PlayStation, supaya ikon ✕ ○ ◻ △ bisa muncul. Game lama mungkin tidak membacanya.")),
        (L.T("Original", "Asli"), OutputMode.Native, L.T("Games use your controller directly. NyaPad's light, buttons, rumble, touchpad and motion settings don't apply. Some games may not read it over Bluetooth; USB is safer.", "Game memakai controllermu langsung. Pengaturan lampu, tombol, getaran, touchpad, dan gerak dari NyaPad tidak berlaku. Lewat Bluetooth, sebagian game mungkin tidak membacanya; USB lebih aman.")),
    ];

    readonly RadioButton[] modes;
    readonly TextBlock about = Ui.T("", fg: Theme.Muted, top: 6);

    public FrameworkElement View { get; }

    public static string Name(OutputMode mode) => Modes.First(m => m.Mode == mode).Name;

    public OutputCard(Action<Func<Profile, Profile>> set)
    {
        modes = [.. Modes.Select(m =>
        {
            var b = Ui.Radio("Choice", "output", m.Name, () => set(p => p with { Output = m.Mode }));
            b.Content = m.Name;
            return b;
        })];
        View = Ui.Card(Ui.Stack(
            Ui.T(L.T("Games see", "Terbaca di game sebagai"), 15, bold: true),
            Ui.Wrap(modes),
            about,
            Ui.T(L.T("If a game is already running, you may need to reopen it after a change.", "Kalau game sedang jalan, mungkin perlu dibuka ulang setelah diganti."), 12, Theme.Muted, top: 6)));
    }

    public void Fill(OutputMode mode)
    {
        foreach (var (button, m) in modes.Zip(Modes)) button.IsChecked = m.Mode == mode;
        about.Text = Modes.First(m => m.Mode == mode).About;
    }
}
