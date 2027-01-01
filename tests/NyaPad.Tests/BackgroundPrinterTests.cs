using System.Collections.Concurrent;
using NyaPad.Core;

namespace NyaPad.Tests;

public class BackgroundPrinterTests
{
    [Fact]
    public async Task Print_returns_even_when_the_console_is_stuck()
    {
        using var stuck = new ManualResetEventSlim();
        var printer = new BackgroundPrinter(_ => stuck.Wait(TimeSpan.FromSeconds(5)));
        var printing = Task.Run(() => { printer.Print("a"); printer.Print("b"); });
        var finished = await Task.WhenAny(printing, Task.Delay(1000)) == printing;
        stuck.Set();
        printer.Dispose();
        Assert.True(finished);
    }

    [Fact]
    public async Task Dispose_gives_up_on_a_stuck_console()
    {
        using var stuck = new ManualResetEventSlim();
        var printer = new BackgroundPrinter(_ => stuck.Wait(TimeSpan.FromSeconds(5)));
        var disposing = Task.Run(() => { printer.Print("a"); printer.Dispose(); });
        var finished = await Task.WhenAny(disposing, Task.Delay(2000)) == disposing;
        stuck.Set();
        Assert.True(finished);
    }

    [Fact]
    public void Dispose_first_prints_what_is_waiting_in_order()
    {
        var lines = new ConcurrentQueue<string>();
        using (var printer = new BackgroundPrinter(lines.Enqueue))
            foreach (var n in Enumerable.Range(0, 50)) printer.Print($"{n}");
        Assert.Equal(Enumerable.Range(0, 50).Select(n => $"{n}"), lines);
    }
}
