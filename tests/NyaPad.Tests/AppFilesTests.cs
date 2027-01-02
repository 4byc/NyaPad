using NyaPad.Core;

namespace NyaPad.Tests;

public sealed class AppFilesTests : IDisposable
{
    readonly string folder = Path.Combine(Path.GetTempPath(), "nyapad-" + Guid.NewGuid().ToString("N"));
    string Settings => Path.Combine(folder, "settings.json");
    string Log => Path.Combine(folder, "nyapad.log");

    public void Dispose()
    {
        if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
    }

    [Fact]
    public void Idle_time_is_kept_and_odd_values_are_off()
    {
        new AppSettings(IdleMinutes: 15).Save(Settings);
        Assert.Equal(15, AppSettings.Load(Settings).IdleMinutes);
        new AppSettings(IdleMinutes: -3).Save(Settings);
        Assert.Equal(0, AppSettings.Load(Settings).IdleMinutes);
        Assert.True(AppSettings.Load(Settings).BatteryNotice); // also for files from before it existed
        new AppSettings { PlayerColors = new() { [2] = new(1, 2, 3) } }.Save(Settings);
        Assert.Equal(new Rgb(1, 2, 3), AppSettings.Load(Settings).PlayerColors![2]);
        new AppSettings { PlayerNumbers = new() { ["x"] = 2 } }.Save(Settings);
        Assert.Equal(2, AppSettings.Load(Settings).PlayerNumbers!["x"]);
    }

    [Fact]
    public void Settings_start_at_default() => Assert.Equal(new AppSettings(), AppSettings.Load(Settings));

    [Fact]
    public void Settings_come_back_after_saving()
    {
        new AppSettings(SetupDone: true, TrayHintShown: true).Save(Settings);
        Assert.Equal(new AppSettings(true, true), AppSettings.Load(Settings));
    }

    [Theory]
    [InlineData("{ half")]
    [InlineData("null")]
    [InlineData("")]
    public void Damaged_settings_go_back_to_default_and_are_kept(string content)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Settings, content);
        Assert.Equal(new AppSettings(), AppSettings.Load(Settings));
        Assert.Equal(content, File.ReadAllText(Settings + ".bad"));
    }

    [Theory]
    [InlineData("{\"SetupDone\": true}")]
    [InlineData("{ half")]
    public void Settings_in_use_by_another_program_do_not_stop_the_start(string content)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Settings, content);
        using (File.Open(Settings, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.Equal(new AppSettings(), AppSettings.Load(Settings));
        using (File.Open(Settings, FileMode.Open, FileAccess.Read, FileShare.Read)) // readable, but cannot be moved
            AppSettings.Load(Settings);
        Assert.True(File.Exists(Settings));
    }

    [Fact]
    public void Log_adds_lines()
    {
        var log = new AppLog(Log);
        log.Write("satu");
        log.Write("dua");
        var lines = File.ReadAllLines(Log);
        Assert.Equal(2, lines.Length);
        Assert.EndsWith("satu", lines[0]);
    }

    [Fact]
    public void Full_log_moves_to_one_old_file()
    {
        var log = new AppLog(Log, maxBytes: 100);
        for (var i = 0; i < 20; i++) log.Write($"baris {i}");
        Assert.Equal(["nyapad.log", "nyapad.old.log"], Directory.GetFiles(folder).Select(Path.GetFileName).Order());
        Assert.InRange(new FileInfo(Log).Length, 1, 200);
        Assert.Contains("baris 19", File.ReadAllText(Log));
    }

    [Fact]
    public void Log_that_cannot_be_written_is_ignored()
    {
        Directory.CreateDirectory(Log); // a folder is in the way
        new AppLog(Log).Write("x");
    }

    [Fact]
    public void Old_settings_get_the_standard_theme()
    {
        var file = Path.GetTempFileName();
        try
        {
            File.WriteAllText(file, """{ "SetupDone": true, "Language": "id" }""");
            Assert.Equal("Midnight", AppSettings.Load(file).Theme);
            (AppSettings.Load(file) with { Theme = "Ocean" }).Save(file);
            Assert.Equal("Ocean", AppSettings.Load(file).Theme);
        }
        finally { File.Delete(file); }
    }
}
