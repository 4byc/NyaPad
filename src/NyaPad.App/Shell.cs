using System.Diagnostics;

namespace NyaPad.App;

static class Shell
{
    /// <summary>Opens a web page, folder or Windows settings page.</summary>
    public static void Open(string target) => Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })?.Dispose();
}
