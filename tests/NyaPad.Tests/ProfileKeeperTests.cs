using NyaPad.Core;

namespace NyaPad.Tests;

public sealed class ProfileKeeperTests : IDisposable
{
    readonly string folder = Directory.CreateTempSubdirectory("nyapad-").FullName;
    readonly List<Profile> applied = [];
    readonly List<string> log = [];
    readonly ProfileKeeper keeper;
    string FilePath => Path.Combine(folder, "profil.json");

    public ProfileKeeperTests() => keeper = new ProfileKeeper(new ProfileStore(FilePath), applied.Add, log.Add);

    public void Dispose() => Directory.Delete(folder, recursive: true);

    static Profile Dimmer(Profile p) => p with { Light = p.Light with { Brightness = p.Light.Brightness - 10 } };

    [Fact]
    public void Loaded_profile_is_applied()
    {
        new ProfileStore(FilePath).Save(Dimmer(Profile.Default));
        keeper.Load();
        Assert.Equal(90, keeper.Current.Light.Brightness);
        Assert.Equal([keeper.Current], applied);
        Assert.False(keeper.Unsaved);
    }

    [Fact]
    public void Change_is_applied_at_once_and_saved_on_flush()
    {
        keeper.Load();
        keeper.Change(Dimmer);
        keeper.Change(Dimmer);
        Assert.Equal(80, applied[^1].Light.Brightness);
        Assert.False(File.Exists(FilePath));
        Assert.True(keeper.Unsaved);

        keeper.Flush();
        Assert.Equal(80, new ProfileStore(FilePath).Load().Light.Brightness);
        Assert.False(keeper.Unsaved);
    }

    [Fact]
    public void Reset_to_defaults_survives_a_restart()
    {
        new ProfileStore(FilePath).Save(new Profile
        {
            Output = OutputMode.PlayStation, Rumble = 10, Light = new() { Mode = LightMode.Rainbow }, Buttons = ButtonMap.Default.With(PadInput.L1, null),
            LeftStick = new() { DeadZone = 9 }, Touchpad = new() { Mouse = true }, Gyro = new() { Mode = GyroMode.Always },
        });
        keeper.Load();
        keeper.Change(_ => Profile.Default);
        keeper.Flush();
        Assert.Equal(Profile.Default, applied[^1]);
        Assert.Equal(Profile.Default, new ProfileStore(FilePath).Load());
    }

    [Fact]
    public void Nothing_changed_means_nothing_written()
    {
        keeper.Load();
        keeper.Change(p => p with { });
        keeper.Flush();
        Assert.False(File.Exists(FilePath));
    }

    [Fact]
    public void Failed_save_is_logged_and_tried_again()
    {
        keeper.Load();
        keeper.Change(Dimmer);
        Directory.CreateDirectory(FilePath); // a folder is in the way
        keeper.Flush();
        keeper.Flush();
        Assert.Single(log);
        Assert.True(keeper.Unsaved);

        Directory.Delete(FilePath);
        keeper.Flush();
        Assert.Equal(90, new ProfileStore(FilePath).Load().Light.Brightness);
    }
}
