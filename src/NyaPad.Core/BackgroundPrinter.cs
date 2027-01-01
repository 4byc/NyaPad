using System.Collections.Concurrent;

namespace NyaPad.Core;

/// <summary>
/// Writes lines from its own thread. Selecting text in a console window blocks every write to it, and that must not
/// stop the controller.
/// </summary>
public sealed class BackgroundPrinter : IDisposable
{
    readonly BlockingCollection<string> lines = [];
    readonly Thread thread;

    public BackgroundPrinter(Action<string> write)
    {
        thread = new Thread(() =>
        {
            foreach (var line in lines.GetConsumingEnumerable()) write(line);
        }) { IsBackground = true, Name = "printer" };
        thread.Start();
    }

    public void Print(string line) => lines.Add(line);

    /// <summary>Prints what is still waiting, but never holds up closing for long.</summary>
    public void Dispose()
    {
        lines.CompleteAdding();
        thread.Join(TimeSpan.FromMilliseconds(500));
    }
}
