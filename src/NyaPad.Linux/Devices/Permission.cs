using System.Diagnostics;

namespace NyaPad.Linux.Devices;

/// <summary>
/// Linux lets only the administrator make virtual controllers. With this rule the person sitting at the PC may, too.
/// It is the same rule that Steam's own package installs.
/// </summary>
static class Permission
{
    public const string Device = "/dev/uinput", File = "/etc/udev/rules.d/60-nyapad.rules";

    public const string Rule = """
        # NyaPad: the person who is logged in at this PC may make virtual controllers
        KERNEL=="uinput", SUBSYSTEM=="misc", TAG+="uaccess", OPTIONS+="static_node=uinput"

        """;

    const string Apply = "udevadm control --reload && udevadm trigger --action=change --subsystem-match=misc --sysname-match=uinput && udevadm settle --timeout=5";

    public static string GiveScript => $"printf %s '{Rule.ReplaceLineEndings("\n")}' > {File} && chmod 644 {File} && (modprobe uinput || true) && {Apply}";
    public static string TakeScript => $"rm -f {File} && {Apply}";

    public static bool Given => OperatingSystem.IsLinux() && Native.CanUse(Device); // the tests also run on Windows
    public static bool Installed => System.IO.File.Exists(File);

    public static Task<(bool Done, string Error)> Give() => AsAdmin(GiveScript);
    public static Task<(bool Done, string Error)> Take() => AsAdmin(TakeScript);

    // The system asks for the password itself; NyaPad never sees it
    static async Task<(bool, string)> AsAdmin(string script)
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo("pkexec", ["/bin/sh", "-c", script]) { RedirectStandardError = true })!;
            var error = await p.StandardError.ReadToEndAsync();
            await p.WaitForExitAsync();
            return (p.ExitCode == 0, error.Trim());
        }
        catch (System.ComponentModel.Win32Exception) { return (false, "pkexec not found"); }
    }
}
