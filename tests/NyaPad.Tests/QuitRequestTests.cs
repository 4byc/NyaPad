using NyaPad.Core;

namespace NyaPad.Tests;

public class QuitRequestTests
{
    readonly string name = $@"Local\NyaPad-Test-{Guid.NewGuid()}";

    [Fact]
    public void Running_copy_hears_the_request()
    {
        using var heard = new ManualResetEventSlim();
        using var listener = QuitRequest.Listen(heard.Set, name);
        Assert.True(QuitRequest.Send(name));
        Assert.True(heard.Wait(5000));
    }

    [Fact]
    public void Nobody_listening_is_told_apart() => Assert.False(QuitRequest.Send(name));
}
