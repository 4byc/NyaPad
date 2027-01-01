using NyaPad.Core;

namespace NyaPad.Tests;

public sealed class HiddenLedgerTests : IDisposable
{
    readonly TempFolder folder = new();
    string FilePath => folder.File(@"sub\hidden.json"); // the folder does not exist yet on a first run
    public void Dispose() => folder.Dispose();

    [Fact]
    public void Missing_file_is_empty()
    {
        var ledger = new HiddenLedger(FilePath);
        Assert.Empty(ledger.Load());
        Assert.Null(ledger.DamagedCopy);
    }

    [Fact]
    public void Added_id_survives_a_restart()
    {
        new HiddenLedger(FilePath).Add(@"HID\A");
        Assert.Equal([@"HID\A"], new HiddenLedger(FilePath).Load());
    }

    [Fact]
    public void Same_id_is_stored_once()
    {
        var ledger = new HiddenLedger(FilePath);
        ledger.Add(@"HID\A");
        ledger.Add(@"hid\a");
        Assert.Single(ledger.Load());
    }

    [Fact]
    public void Remove_deletes_only_that_id()
    {
        var ledger = new HiddenLedger(FilePath);
        ledger.Add("A");
        ledger.Add("B");
        ledger.Remove("a");
        Assert.Equal(["B"], ledger.Load());
    }

    [Theory]
    [InlineData("{{{")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[null]")]
    public void Damaged_file_is_set_aside_and_treated_as_empty(string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, content);
        var ledger = new HiddenLedger(FilePath);
        Assert.Empty(ledger.Load());
        Assert.Equal(content, File.ReadAllText(FilePath + ".bad"));
        Assert.Equal(FilePath + ".bad", ledger.DamagedCopy);
        ledger.Add("A");
        Assert.Equal(["A"], ledger.Load());
    }
}
