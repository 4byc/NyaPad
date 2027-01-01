using System.Windows;
using System.Windows.Controls;
using NyaPad.Core;

namespace NyaPad.App;

/// <summary>A page title with the active profile on the right. Clicking it opens the profiles.</summary>
sealed class ProfileChip
{
    readonly ProfileKeeper profile;
    readonly Button button;

    public FrameworkElement View { get; }

    public ProfileChip(string title, ProfileKeeper profile, Action openProfiles)
    {
        this.profile = profile;
        button = Ui.Button("", openProfiles);
        button.Padding = new Thickness(12, 5, 12, 5);
        button.VerticalAlignment = VerticalAlignment.Top;
        DockPanel.SetDock(button, Dock.Right);
        var row = new DockPanel();
        row.Children.Add(button);
        row.Children.Add(Ui.Title(title));
        View = row;
    }

    public void Show() => button.Content = L.T("Profile: ", "Profil: ") + profile.Active.Title;
}
