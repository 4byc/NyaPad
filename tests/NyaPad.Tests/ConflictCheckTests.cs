using NyaPad.Core;

namespace NyaPad.Tests;

public class ConflictCheckTests
{
    [Fact]
    public void Finds_known_programs_whatever_the_case() =>
        Assert.Equal(["DS4Windows", "DSX"], ConflictCheck.Find(["ds4windows", "DSX", "explorer"]));

    [Theory]
    [InlineData("DualSenseX", "DSX")]
    [InlineData("steam", "Steam (Steam Input)")]
    public void Shows_the_name_people_know(string process, string shown) =>
        Assert.Equal([shown], ConflictCheck.Find([process]));

    [Fact]
    public void Lists_each_program_once() =>
        Assert.Equal(["DSX"], ConflictCheck.Find(["DSX", "dsx", "DualSenseX"]));

    [Fact]
    public void Nothing_running_means_no_conflicts() => Assert.Empty(ConflictCheck.Find(["explorer", "steamwebhelper"]));
}
