using System.Windows;
using System.Windows.Controls;
using NyaPad.Core;

namespace NyaPad.App;

/// <summary>"Reset to defaults" in the settings. Asks once more, because it can't be undone.</summary>
sealed class ResetCard
{
    readonly ProfileKeeper profile;
    readonly Button start, confirm, cancel;
    readonly TextBlock note = Ui.T("", fg: Theme.Accent2, top: 8);
    bool done;

    public FrameworkElement View { get; }

    public ResetCard(ProfileKeeper profile)
    {
        this.profile = profile;
        start = Ui.Button(L.T("Reset to defaults", "Kembalikan ke awal"), Ask);
        confirm = Ui.Button(L.T("Yes, reset everything", "Ya, kembalikan semua"), () =>
        {
            profile.Change(_ => Profile.Default);
            Set(asking: false, done: true);
        }, primary: true);
        cancel = Ui.Button(L.T("Cancel", "Batal"), () => Set(asking: false, done: false));
        View = Ui.Card(Ui.Stack(
            Ui.T(L.T("Reset to defaults", "Kembalikan ke awal"), 15, bold: true),
            Ui.T(L.T("Resets the light, buttons, sticks, rumble, touchpad, motion and what games see. Language, Start with Windows and setup stay as they are.", "Mengembalikan lampu, tombol, stik, getaran, touchpad, gerak, dan mode controller di game. Bahasa, Jalan bersama Windows, dan setup tidak berubah."), fg: Theme.Muted, top: 2),
            note,
            Ui.Buttons(start, confirm, cancel)));
        Set(false, false);
    }

    public void Ask() => Set(asking: true, done: false);

    public void Show()
    {
        var changed = profile.Current != Profile.Default;
        start.Enable(changed);
        if (changed && done) Set(asking: false, done: false);
    }

    void Set(bool asking, bool done)
    {
        this.done = done;
        start.Show(!asking);
        confirm.Show(asking);
        cancel.Show(asking);
        note.Text = asking ? L.T("Your own settings will be gone. This can't be undone.", "Pengaturan buatanmu akan hilang dan tidak bisa dikembalikan.")
            : done ? L.T("Everything is back to the defaults.", "Semua sudah kembali ke awal.") : "";
        note.Foreground = asking ? Theme.Warn : Theme.Accent2;
        note.Show(note.Text != "");
    }
}
