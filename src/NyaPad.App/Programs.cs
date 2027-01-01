using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace NyaPad.App;

/// <summary>An app with a window that is open now. Name is the process name; File is null when Windows does not tell.</summary>
sealed record RunningProgram(string Name, string Title, string? File, DateTime Started)
{
    public ImageSource? Icon { get; init; }
    public bool Is(string? process) => string.Equals(Name, process, StringComparison.OrdinalIgnoreCase);
}

static class Programs
{
    // Parts of Windows that have a window of their own
    static readonly HashSet<string> Hidden = new(["explorer", "ApplicationFrameHost", "TextInputHost", "SystemSettings", "ShellExperienceHost", "StartMenuExperienceHost", "SearchHost", "LockApp"], StringComparer.OrdinalIgnoreCase);
    static readonly Dictionary<string, ImageSource?> icons = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The newest first. Takes a while, so not for the window's thread.</summary>
    public static IReadOnlyList<RunningProgram> Open()
    {
        var found = new List<RunningProgram>();
        foreach (var p in Process.GetProcesses())
            using (p)
            {
                try
                {
                    if (p.Id == Environment.ProcessId || Hidden.Contains(p.ProcessName) || p.MainWindowTitle is not { Length: > 0 } title) continue;
                    var (file, started) = Details(p.Id);
                    found.Add(new RunningProgram(p.ProcessName, Short(title), file, started) { Icon = Icon(file) });
                }
                catch (InvalidOperationException) { } // closed in the meantime
            }
        return [.. found.OrderByDescending(p => p.Started).DistinctBy(p => p.Name)];
    }

    /// <summary>"Document - Program" becomes "Program".</summary>
    static string Short(string title)
    {
        var name = title[(title.LastIndexOf(" - ", StringComparison.Ordinal) is var at and >= 0 ? at + 3 : 0)..].Trim();
        if (name == "") name = title.Trim();
        return name.Length > 40 ? name[..40].TrimEnd() : name;
    }

    /// <summary>The picture of a program, or null. Remembered per file.</summary>
    public static ImageSource? Icon(string? file)
    {
        if (file == null) return null;
        lock (icons)
        {
            if (!icons.TryGetValue(file, out var icon)) icons[file] = icon = Read(file);
            return icon;
        }
    }

    static BitmapSource? Read(string file)
    {
        var handles = new IntPtr[1];
        if (!File.Exists(file) || PrivateExtractIcons(file, 0, 64, 64, handles, null, 1, 0) is 0 or uint.MaxValue || handles[0] == IntPtr.Zero) return null;
        try
        {
            var image = Imaging.CreateBitmapSourceFromHIcon(handles[0], Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            image.Freeze();
            return image;
        }
        catch (Exception e) when (e is COMException or ArgumentException or Win32Exception) { return null; }
        finally { DestroyIcon(handles[0]); }
    }

    // Asks for so little that it also works for programs that run as administrator
    static (string? File, DateTime Started) Details(int id)
    {
        const uint QueryLimited = 0x1000;
        var process = OpenProcess(QueryLimited, false, id);
        if (process == IntPtr.Zero) return (null, default);
        try
        {
            var path = new StringBuilder(1024);
            var length = path.Capacity;
            var file = QueryFullProcessImageName(process, 0, path, ref length) ? path.ToString() : null;
            return (file, GetProcessTimes(process, out var started, out _, out _, out _) ? DateTime.FromFileTimeUtc(started) : default);
        }
        finally { CloseHandle(process); }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern uint PrivateExtractIcons(string file, int index, int width, int height, IntPtr[] icons, uint[]? ids, uint count, uint flags);
    [DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr icon);
    [DllImport("kernel32.dll")]
    static extern IntPtr OpenProcess(uint access, bool inherit, int id);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder path, ref int length);
    [DllImport("kernel32.dll")]
    static extern bool GetProcessTimes(IntPtr process, out long started, out long ended, out long kernel, out long user);
    [DllImport("kernel32.dll")]
    static extern bool CloseHandle(IntPtr handle);
}
