using System.Runtime.CompilerServices;
using Nefarius.Drivers.HidHide;
using Nefarius.Drivers.HidHide.Exceptions;
using NyaPad.Core;
using NyaPad.Devices;

namespace NyaPad.Tests;

public sealed class HidHideHiderTests : IDisposable
{
    const string Exe = @"C:\NyaPad\NyaPad.exe";
    readonly TempFolder folder = new();
    readonly FakeHidHide hidHide = new();
    readonly HiddenLedger ledger;
    readonly HidHideHider hider;

    public HidHideHiderTests()
    {
        ledger = new HiddenLedger(folder.File("hidden.json"));
        hider = new HidHideHider(hidHide, ledger, Exe, retryDelay: TimeSpan.Zero);
    }

    public void Dispose() => folder.Dispose();

    [Fact]
    public void Prepare_allows_this_app_and_turns_hiding_on_without_touching_other_apps()
    {
        hidHide.Apps.Add(@"C:\DS4Windows\DS4Windows.exe");
        hider.Prepare();
        hider.Prepare();
        Assert.Equal([@"C:\DS4Windows\DS4Windows.exe", Exe], hidHide.Apps);
        Assert.True(hidHide.IsActive);
    }

    [Fact]
    public void Inverted_app_list_is_refused_because_games_would_see_both_controllers()
    {
        hidHide.IsAppListInverted = true;
        Assert.Throws<InvalidOperationException>(hider.Prepare);
        Assert.Empty(hidHide.Apps);
    }

    [Fact]
    public void Cloak_turned_on_by_us_is_turned_off_again()
    {
        hider.Prepare();
        hider.Dispose();
        Assert.False(hidHide.IsActive);
    }

    [Fact]
    public void Cloak_that_was_on_stays_on()
    {
        hidHide.IsActive = true;
        hider.Prepare();
        hider.Dispose();
        Assert.True(hidHide.IsActive);
    }

    [Fact]
    public void Hide_then_unhide_leaves_nothing_behind()
    {
        hider.Hide("A");
        Assert.Equal(["A"], hidHide.Blocked);
        hider.Unhide("A");
        Assert.Empty(hidHide.Blocked);
        Assert.Empty(ledger.Load());
    }

    [Fact]
    public void Device_hidden_by_the_user_stays_hidden()
    {
        hidHide.Blocked.Add("A");
        hider.Hide("a");
        hider.Unhide("a");
        Assert.Equal(0, hider.RestoreLeftovers());
        Assert.Equal(["A"], hidHide.Blocked);
    }

    [Fact]
    public void Leftovers_of_a_crash_are_restored_by_the_next_run()
    {
        hidHide.Blocked.Add("USER");
        hider.Hide("A");
        var nextRun = new HidHideHider(hidHide, new HiddenLedger(folder.File("hidden.json")), Exe);
        Assert.Equal(1, nextRun.RestoreLeftovers());
        Assert.Equal(["USER"], hidHide.Blocked);
        Assert.Empty(ledger.Load());
    }

    [Fact]
    public void Forget_shows_hidden_controllers_and_removes_only_this_app()
    {
        hidHide.Apps.AddRange([@"C:\DS4Windows\DS4Windows.exe", Exe.ToUpperInvariant()]);
        hidHide.Blocked.Add("of another program");
        hider.Hide("A");
        hider.Forget();
        Assert.Equal([@"C:\DS4Windows\DS4Windows.exe"], hidHide.Apps);
        Assert.Equal(["of another program"], hidHide.Blocked);
    }

    [Fact]
    public void Busy_driver_is_tried_again()
    {
        hidHide.BusyTimes = 3;
        hider.Hide("A");
        Assert.Equal(["A"], hidHide.Blocked);
        hidHide.BusyTimes = 3;
        hider.Unhide("A");
        Assert.Empty(hidHide.Blocked);
    }

    [Fact]
    public void Driver_that_stays_busy_is_reported_and_nothing_is_written_down()
    {
        hidHide.BusyTimes = int.MaxValue;
        Assert.Throws<HideFailedException>(() => hider.Hide("A"));
        Assert.Empty(ledger.Load());
    }

    [Fact]
    public void Failed_hide_is_not_written_down()
    {
        hidHide.OnBlock = () => throw new InvalidOperationException("refused");
        Assert.ThrowsAny<Exception>(() => hider.Hide("A"));
        Assert.Empty(ledger.Load());
    }

    [Fact]
    public void Device_is_written_down_before_it_is_hidden()
    {
        hidHide.OnBlock = () => Assert.Equal(["A"], ledger.Load());
        hider.Hide("A");
        Assert.Equal(["A"], hidHide.Blocked);
    }

    sealed class FakeHidHide : IHidHideControlService
    {
        public List<string> Blocked { get; } = [];
        public List<string> Apps { get; } = [];
        public Action? OnBlock { get; set; }
        public bool IsActive { get; set; }
        public bool IsInstalled => true;
        public bool IsDriverNodePresent => true;
        public bool IsOperational => true;
        public Version LocalDriverVersion => new(1, 4);
        public bool IsAppListInverted { get; set; }
        public int BusyTimes { get; set; }
        public IReadOnlyList<string> BlockedInstanceIds => BusyTimes-- > 0 ? throw Busy() : Blocked;

        // the library does not let others create this exception
        static Exception Busy() => (Exception)RuntimeHelpers.GetUninitializedObject(typeof(HidHideDriverAccessFailedException));
        public IReadOnlyList<string> ApplicationPaths => Apps;
        public void AddBlockedInstanceId(string id) { OnBlock?.Invoke(); Blocked.Add(id); }
        public void RemoveBlockedInstanceId(string id) => Blocked.RemoveAll(b => b.Equals(id, StringComparison.OrdinalIgnoreCase));
        public void ClearBlockedInstancesList() => throw new InvalidOperationException("never clear the user's list");
        public void AddApplicationPath(string path, bool throwIfInvalid) => Apps.Add(path);
        public void RemoveApplicationPath(string path) => Apps.Remove(path);
        public void ClearApplicationsList() => throw new InvalidOperationException("never clear the user's list");
    }
}
