using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace NyaPad.App;

/// <summary>One NyaPad per Windows session. A second one asks the first to show its window, and exits.</summary>
sealed class SingleInstance : IDisposable
{
    readonly Mutex mutex;
    readonly EventWaitHandle show = new(false, EventResetMode.AutoReset, @"Local\NyaPad-Show");

    SingleInstance(Mutex mutex) => this.mutex = mutex;

    /// <summary>Null if NyaPad already runs; that one shows its window now.</summary>
    public static SingleInstance? Claim()
    {
        var mutex = new Mutex(false, "NyaPad", out var first);
        var instance = new SingleInstance(mutex);
        if (first) return instance;
        AllowSetForegroundWindow(-1); // any program: lets the first one come to the front
        instance.show.Set();
        instance.Dispose();
        return null;
    }

    public void OnShowRequested(Action action)
    {
        var dispatcher = System.Windows.Threading.Dispatcher.CurrentDispatcher;
        ThreadPool.RegisterWaitForSingleObject(show, (_, _) => dispatcher.BeginInvoke(action), null, Timeout.Infinite, executeOnlyOnce: false);
    }

    public static void BringToFront(Window w)
    {
        w.Show();
        if (w.WindowState == WindowState.Minimized) w.WindowState = WindowState.Normal;
        w.Activate();
        SetForegroundWindow(new WindowInteropHelper(w).Handle);
    }

    public void Dispose()
    {
        mutex.Dispose();
        show.Dispose();
    }

    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int processId);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hWnd);
}
