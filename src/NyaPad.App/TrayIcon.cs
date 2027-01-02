using NyaPad.Core;
using Forms = System.Windows.Forms;

namespace NyaPad.App;

sealed class TrayIcon : IDisposable
{
    readonly Forms.NotifyIcon icon;

    readonly Action open, exit, disconnect;
    bool canDisconnect;
    readonly ProfileKeeper profile;

    public TrayIcon(Action open, Action exit, Action disconnect, ProfileKeeper profile)
    {
        (this.open, this.exit, this.disconnect, this.profile) = (open, exit, disconnect, profile);
        using var image = typeof(TrayIcon).Assembly.GetManifestResourceStream("nyapad.ico")!;
        icon = new Forms.NotifyIcon
        {
            Icon = new System.Drawing.Icon(image, Forms.SystemInformation.SmallIconSize),
            Text = "NyaPad",
            Visible = true,
        };
        SetMenu();
        icon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left) open();
        };
        icon.BalloonTipClicked += (_, _) => open();
    }

    /// <summary>Builds the menu in the current language.</summary>
    public void SetMenu()
    {
        icon.ContextMenuStrip?.Dispose();
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add(L.T("Open NyaPad", "Buka NyaPad"), null, (_, _) => open());
        var profiles = new Forms.ToolStripMenuItem(L.T("Profile", "Profil"));
        profiles.DropDownItems.Add(""); // an empty menu would not open
        profiles.DropDownOpening += (_, _) =>
        {
            profiles.DropDownItems.Clear();
            foreach (var p in profile.Set.Items)
                profiles.DropDownItems.Add(new Forms.ToolStripMenuItem(p.Title.Replace("&", "&&"), null, (_, _) => profile.Select(p.Id)) { Checked = p.Id == profile.Active.Id });
        };
        menu.Items.Add(profiles);
        var off = menu.Items.Add(L.T("Disconnect controllers", "Putuskan controller"), null, (_, _) => disconnect());
        menu.Opening += (_, _) => off.Enabled = canDisconnect;
        menu.Items.Add(L.T("Exit", "Keluar"), null, (_, _) => exit());
        icon.ContextMenuStrip = menu;
    }

    public void Show(EngineStatus status)
    {
        canDisconnect = status.Players.Any(p => p is { Connected: true, Pad.IsBluetooth: true });
        var text = "NyaPad: " + StatusText.Headline(status);
        if (status is { Pad: not null, Battery: { } battery }) text += $" ({battery}%)";
        if (icon.Text != text) icon.Text = text;
    }

    public void Say(string text) => icon.ShowBalloonTip(5000, "NyaPad", text, Forms.ToolTipIcon.None);

    public void Dispose()
    {
        icon.Visible = false; // otherwise the icon stays until the mouse touches it
        icon.ContextMenuStrip?.Dispose();
        icon.Dispose();
    }
}
