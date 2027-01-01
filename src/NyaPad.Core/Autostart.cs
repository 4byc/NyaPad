using Microsoft.Win32;

namespace NyaPad.Core;

/// <summary>Starts NyaPad in the tray when the user logs on. <paramref name="run"/> is the "Run" registry key.</summary>
public sealed class Autostart(RegistryKey run, string exePath)
{
    const string Name = "NyaPad";
    readonly string command = $"\"{exePath}\" --tray";

    public static RegistryKey OpenRunKey() => Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");

    public bool IsOn => string.Equals(run.GetValue(Name) as string, command, StringComparison.OrdinalIgnoreCase);

    public void Set(bool on)
    {
        if (on) run.SetValue(Name, command);
        else run.DeleteValue(Name, throwOnMissingValue: false);
    }
}
