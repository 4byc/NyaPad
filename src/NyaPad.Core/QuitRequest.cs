namespace NyaPad.Core;

/// <summary>Lets the installer ask a running NyaPad to close by itself, so the controller is shown again first.</summary>
public static class QuitRequest
{
    const string Default = @"Local\NyaPad-Quit";

    /// <summary><paramref name="quit"/> runs on a background thread.</summary>
    public static IDisposable Listen(Action quit, string name = Default)
    {
        var signal = new EventWaitHandle(false, EventResetMode.AutoReset, name);
        ThreadPool.RegisterWaitForSingleObject(signal, (_, _) => quit(), null, Timeout.Infinite, executeOnlyOnce: true);
        return signal;
    }

    /// <summary>False if no NyaPad is listening.</summary>
    public static bool Send(string name = Default)
    {
        if (!EventWaitHandle.TryOpenExisting(name, out var signal)) return false;
        using (signal) return signal.Set();
    }
}
