using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using NyaPad.Core;

namespace NyaPad.App;

/// <summary>The setting for the update check, and a button to check now.</summary>
sealed class UpdateCard
{
    readonly Updates updates;
    readonly TextBlock result = Ui.T("", fg: Theme.Accent2, top: 8);
    readonly Button now, page;

    public FrameworkElement View { get; }

    public UpdateCard(Updates updates, bool atStart, Action<bool> setAtStart)
    {
        this.updates = updates;
        var box = Ui.Check(L.T("Check for a new version when NyaPad opens", "Cek versi baru saat NyaPad dibuka"), setAtStart);
        (box.IsChecked, box.Margin) = (atStart, new Thickness(0, 10, 0, 0));
        now = Ui.Button(L.T("Check now", "Cek sekarang"), () => _ = updates.Check());
        page = Ui.Button(L.T("Open download page", "Buka halaman unduhan"), () => Open(updates), primary: true);
        View = Ui.Card(Ui.Stack(
            Ui.Heading(L.T("New versions", "Versi baru")),
            Ui.T(L.T("Asks github.com which version is the newest. It sends nothing about you or your controllers, and installs nothing.", "Bertanya ke github.com versi mana yang terbaru. Tidak mengirim data tentang kamu atau controllermu, dan tidak memasang apa pun."), fg: Theme.Muted, top: 2),
            box, result, Ui.Buttons(page, now)));
    }

    public void Show()
    {
        result.Text = updates.Step switch
        {
            UpdateStep.Checking => L.T("Checking…", "Sedang mengecek…"),
            UpdateStep.Current => L.T("You have the newest version.", "Kamu sudah pakai versi terbaru."),
            UpdateStep.Found => Found(updates.Found!),
            UpdateStep.Failed => L.T("Couldn't check. Look at your internet connection and try again.", "Belum bisa mengecek. Cek koneksi internetmu, lalu coba lagi."),
            _ => "",
        };
        result.Show(result.Text != "");
        page.Show(updates.Found != null);
        now.Enable(updates.Step != UpdateStep.Checking);
    }

    public static string Found(Release r) => L.T($"NyaPad {r.Version} is out.", $"NyaPad {r.Version} sudah ada.");

    public static void Open(Updates updates)
    {
        if (updates.Found is { } r) Shell.Open(r.Page);
    }

    /// <summary>GitHub's answer about the newest release. Only the name of the program goes along, which GitHub asks for.</summary>
    public static async Task<string> Ask()
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(8), MaxResponseContentBufferSize = 1 << 20 };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("NyaPad");
        return await http.GetStringAsync(Updates.Latest);
    }
}
