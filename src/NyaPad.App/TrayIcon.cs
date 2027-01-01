using NyaPad.Core;
using Forms = System.Windows.Forms;

namespace NyaPad.App;

sealed class TrayIcon : IDisposable
{
    readonly Forms.NotifyIcon icon;

    readonly Action open, exit;

    public TrayIcon(Action open, Action exit)
    {
        (this.open, this.exit) = (open, exit);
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
        menu.Items.Add(L.T("Exit", "Keluar"), null, (_, _) => exit());
        icon.ContextMenuStrip = menu;
    }

    public void Show(EngineStatus status)
    {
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
