using NyaPad.Core;
using Forms = System.Windows.Forms;

namespace NyaPad.App;

sealed class TrayIcon : IDisposable
{
    readonly Forms.NotifyIcon icon;

    public TrayIcon(Action open, Action exit)
    {
        using var image = typeof(TrayIcon).Assembly.GetManifestResourceStream("nyapad.ico")!;
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Buka NyaPad", null, (_, _) => open());
        menu.Items.Add("Keluar", null, (_, _) => exit());
        icon = new Forms.NotifyIcon
        {
            Icon = new System.Drawing.Icon(image, Forms.SystemInformation.SmallIconSize),
            ContextMenuStrip = menu,
            Text = "NyaPad",
            Visible = true,
        };
        icon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left) open();
        };
        icon.BalloonTipClicked += (_, _) => open();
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
