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
    readonly TextBlock about = Ui.T("", fg: Theme.Muted, top: 2);
    bool done;

    public FrameworkElement View { get; }

    public ResetCard(ProfileKeeper profile)
    {
        this.profile = profile;
        start = Ui.Button(L.T("Reset to defaults", "Kembalikan ke awal"), Ask);
        confirm = Ui.Button(L.T("Yes, reset it", "Ya, kembalikan"), () =>
        {
            profile.Change(_ => Profile.Default);
            Set(asking: false, done: true);
        });
        (confirm.Foreground, confirm.BorderBrush) = (Theme.Bad, Theme.Bad);
        cancel = Ui.Button(L.T("Cancel", "Batal"), () => Set(asking: false, done: false));
        View = Ui.Card(Ui.Stack(
            Ui.T(L.T("Reset to defaults", "Kembalikan ke awal"), 15, bold: true),
            about,
            note,
            Ui.Buttons(start, confirm, cancel)));
        Set(false, false);
    }

    public void Ask() => Set(asking: true, done: false);

    public void Show()
    {
        var name = profile.Active.Title;
        about.Text = L.T($"Resets the light, controls and mode of the active profile, {name}. Your other profiles and these settings stay as they are.", $"Mengembalikan lampu, kontrol, dan mode di profil yang aktif, {name}. Profil lain dan pengaturan di halaman ini tidak berubah.");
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
        note.Text = asking ? L.T("Your settings in this profile will be gone. This can't be undone.", "Pengaturanmu di profil ini akan hilang dan tidak bisa dikembalikan.")
            : done ? L.T("This profile is back to the defaults.", "Profil ini sudah kembali ke awal.") : "";
        note.Foreground = asking ? Theme.Warn : Theme.Accent2;
        note.Show(note.Text != "");
    }
}
