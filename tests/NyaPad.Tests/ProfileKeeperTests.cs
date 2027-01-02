using NyaPad.Core;

namespace NyaPad.Tests;

public sealed class ProfileKeeperTests : IDisposable
{
    readonly string folder = Directory.CreateTempSubdirectory("nyapad-").FullName;
    readonly List<Profile> applied = [];
    readonly List<string> log = [];
    readonly ProfileKeeper keeper;
    string FilePath => Path.Combine(folder, "profiles.json");
    string OldPath => Path.Combine(folder, "profil.json");
    ProfileSetStore Store => new(FilePath, OldPath);
    Profile Saved => Store.Load().Items[0].Profile;

    public ProfileKeeperTests() => keeper = new ProfileKeeper(Store, applied.Add, log.Add);

    public void Dispose() => Directory.Delete(folder, recursive: true);

    static Profile Dimmer(Profile p) => p with { Light = p.Light with { Brightness = p.Light.Brightness - 10 } };

    [Fact]
    public void A_player_can_have_another_profile_and_edit_it()
    {
        IReadOnlyDictionary<int, Profile> players = new Dictionary<int, Profile>();
        keeper.PlayersChanged += p => players = p;
        keeper.Load();
        Assert.Equal(keeper.Active, keeper.Of(2));
        keeper.MakeOwn(2);
        Assert.Equal("P2", keeper.Of(2).Name);
        Assert.True(keeper.Active.IsDefault); // making one doesn't select it
        keeper.Editing = 2;
        keeper.Change(Dimmer);
        Assert.Equal((100, 90), (keeper.Current.Light.Brightness, players[2].Light.Brightness));
        keeper.Editing = 1;
        keeper.Change(p => Dimmer(Dimmer(p)));
        Assert.Equal((80, 90), (keeper.Current.Light.Brightness, players[2].Light.Brightness));
        keeper.Flush();
        Assert.Equal(keeper.Of(2).Id, Store.Load().Players![2]);
        keeper.Delete(keeper.Of(2).Id);
        Assert.Empty(players);
        Assert.Equal(keeper.Active, keeper.Of(2));
    }

    [Fact]
    public void A_player_goes_back_to_the_active_profile()
    {
        keeper.Load();
        keeper.Add("Racing");
        var racing = keeper.Active.Id;
        keeper.Assign(1, 0); // player 1 has the active profile, so this selects it
        Assert.True(keeper.Active.IsDefault);
        keeper.Assign(2, racing);
        Assert.True(keeper.HasOwn(2));
        keeper.Assign(2, 999);
        Assert.Equal(racing, keeper.Of(2).Id);
        keeper.Assign(2, null);
        Assert.False(keeper.HasOwn(2));
    }

    [Fact]
    public void Player_profiles_edited_by_hand_are_cleaned()
    {
        var set = ProfileSet.From(Profile.Default) with { Players = new Dictionary<int, int> { [1] = 0, [2] = 0, [3] = 7 } };
        Assert.Equal([2], set.Checked().Players!.Keys);
    }

    [Fact]
    public void Loaded_profile_is_applied()
    {
        new ProfileStore(OldPath).Save(Dimmer(Profile.Default));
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
        Assert.Equal(80, Saved.Light.Brightness);
        Assert.False(keeper.Unsaved);
    }

    [Fact]
    public void Reset_to_defaults_survives_a_restart()
    {
        new ProfileStore(OldPath).Save(new Profile
        {
            Output = OutputMode.PlayStation, Rumble = 10, Light = new() { Mode = LightMode.Rainbow }, Buttons = ButtonMap.Default.With(PadInput.L1, null),
            LeftStick = new() { DeadZone = 9 }, Touchpad = new() { Mouse = true }, Gyro = new() { Mode = GyroMode.Always },
        });
        keeper.Load();
        keeper.Change(_ => Profile.Default);
        keeper.Flush();
        Assert.Equal(Profile.Default, applied[^1]);
        Assert.Equal(Profile.Default, Saved);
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
        Assert.Equal(90, Saved.Light.Brightness);
    }

    [Fact]
    public void Old_settings_become_the_default_profile_and_stay_on_disk()
    {
        new ProfileStore(OldPath).Save(Dimmer(Profile.Default));
        keeper.Load();
        Assert.True(keeper.Active.IsDefault);
        keeper.Change(Dimmer);
        keeper.Flush();
        Assert.Equal(80, Saved.Light.Brightness);
        Assert.Equal(90, new ProfileStore(OldPath).Load().Light.Brightness);
    }

    // 0 = default, 1 = "Tekken" for TekkenGame, 2 = "Sekiro" for sekiro; each with its own brightness
    void LoadGames()
    {
        static Profile Light(int b) => new() { Light = new() { Brightness = b } };
        Store.Save(new ProfileSet(0, [new(0, "", null, Light(100)), new(1, "Tekken", "TekkenGame", Light(10)), new(2, "Sekiro", "sekiro", Light(20))]));
        keeper.Load();
    }

    int Bright => applied[^1].Light.Brightness;

    [Fact]
    public void Selected_profile_is_edited_and_remembered()
    {
        LoadGames();
        keeper.Select(2);
        keeper.Change(p => p with { Rumble = 7 });
        keeper.Flush();
        keeper.Load();
        Assert.Equal((2, 7), (keeper.Active.Id, keeper.Current.Rumble));
        Assert.Equal(100, keeper.Set.Find(0)!.Profile.Rumble);
    }

    [Fact]
    public void New_profile_copies_the_active_one()
    {
        LoadGames();
        keeper.Select(1);
        keeper.Add("Desktop");
        Assert.Equal((3, "Desktop", (string?)null, 10), (keeper.Active.Id, keeper.Active.Name, keeper.Active.Game, keeper.Current.Light.Brightness));
        Assert.Equal(3, keeper.Set.Selected);
    }

    [Fact]
    public void New_profiles_get_different_names()
    {
        keeper.Load();
        keeper.Add("New");
        keeper.Add("New");
        Assert.Equal(["", "New", "New 2"], keeper.Set.Items.Select(i => i.Name));
    }

    [Fact]
    public void Game_switches_the_profile_and_closing_it_switches_back()
    {
        LoadGames();
        keeper.Follow(["explorer", "tekkengame"]);
        Assert.Equal((1, 10), (keeper.Active.Id, Bright));
        var count = applied.Count;
        keeper.Follow(["tekkengame"]);
        Assert.Equal(count, applied.Count); // nothing new to apply
        keeper.Follow(["explorer"]);
        Assert.Equal((0, 100), (keeper.Active.Id, Bright));
        Assert.False(keeper.Unsaved); // switching is not a setting
    }

    [Fact]
    public void Choice_by_hand_during_a_game_stays()
    {
        LoadGames();
        keeper.Follow(["sekiro"]);
        keeper.Select(0);
        keeper.Follow(["sekiro"]);
        Assert.Equal(0, keeper.Active.Id);
        keeper.Follow([]);
        Assert.Equal(0, keeper.Active.Id);
        keeper.Follow(["sekiro"]);
        Assert.Equal(2, keeper.Active.Id);
    }

    [Fact]
    public void Closing_a_game_whose_profile_was_chosen_by_hand_goes_to_the_default()
    {
        LoadGames();
        keeper.Select(2); // for example to edit it before playing
        keeper.Follow(["sekiro"]);
        keeper.Follow([]);
        Assert.Equal((0, 0), (keeper.Active.Id, keeper.Set.Selected));
    }

    [Fact]
    public void Without_a_game_the_chosen_profile_stays()
    {
        LoadGames();
        keeper.Select(2);
        keeper.Follow(["explorer"]);
        Assert.Equal(2, keeper.Active.Id);
    }

    [Fact]
    public void Game_belongs_to_one_profile()
    {
        LoadGames();
        keeper.AddGame(2, "TEKKENGAME");
        Assert.Equal(["", "", "sekiro TEKKENGAME"], keeper.Set.Items.Select(i => string.Join(" ", i.Games.Select(g => g.Name))));
    }

    [Fact]
    public void Game_given_while_it_runs_switches_at_once()
    {
        LoadGames();
        keeper.AddGame(1, "other");
        keeper.Follow(["other"]);
        Assert.Equal(1, keeper.Active.Id);
        keeper.RemoveGame(1, "other");
        keeper.Follow(["other"]);
        Assert.Equal(0, keeper.Active.Id);
    }

    [Fact]
    public void Deleting_the_active_profile_returns_to_the_default()
    {
        LoadGames();
        keeper.Select(1);
        keeper.Delete(1);
        Assert.Equal((0, 0, 100), (keeper.Active.Id, keeper.Set.Selected, Bright));
        Assert.Equal([0, 2], keeper.Set.Items.Select(i => i.Id));
    }

    [Fact]
    public void Default_cannot_be_deleted_renamed_or_given_a_game()
    {
        LoadGames();
        var before = keeper.Set;
        keeper.Delete(0);
        keeper.Rename(0, "x");
        keeper.AddGame(0, "x");
        Assert.Same(before, keeper.Set);
    }

    [Theory]
    [InlineData("  Tekken 7 ", "Tekken 7")]
    [InlineData("   ", "Tekken")]
    public void Rename(string typed, string expected)
    {
        LoadGames();
        keeper.Select(1);
        keeper.Rename(1, typed);
        Assert.Equal((expected, expected), (keeper.Set.Find(1)!.Name, keeper.Active.Name));
    }

    [Theory]
    [InlineData("""{ "Selected": 9, "Items": null }""", 1)]
    [InlineData("""{ "Selected": 9, "Items": [null, { "Id": 4, "Name": "", "Profile": null }, { "Id": 4 }] }""", 2)]
    public void Odd_file_still_gives_a_default_profile(string json, int count)
    {
        File.WriteAllText(FilePath, json);
        keeper.Load();
        Assert.Equal(count, keeper.Set.Items.Count);
        Assert.Equal((true, Profile.Default), (keeper.Active.IsDefault, keeper.Current));
    }

    [Fact]
    public void Locked_file_is_read_again_and_never_overwritten()
    {
        LoadGames();
        using (File.Open(FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            keeper.Load();
            keeper.Change(Dimmer);
            keeper.Flush();
            Assert.Single(keeper.Set.Items);
        }
        keeper.Flush();
        Assert.Equal(3, keeper.Set.Items.Count);
        Assert.Equal(100, Bright);
        keeper.Flush();
        Assert.Equal(3, Store.Load().Items.Count);
    }

    [Fact]
    public void Locked_old_file_is_read_again_too()
    {
        new ProfileStore(OldPath).Save(Dimmer(Profile.Default));
        using (File.Open(OldPath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            keeper.Load();
            keeper.Change(p => p with { Rumble = 1 });
            keeper.Flush();
            Assert.False(File.Exists(FilePath));
        }
        keeper.Flush();
        Assert.Equal(90, keeper.Current.Light.Brightness);
    }

    static TimeSpan At(int seconds) => TimeSpan.FromSeconds(seconds);

    void PlayStationForTekken()
    {
        LoadGames();
        keeper.Select(1);
        keeper.Change(p => p with { Output = OutputMode.PlayStation });
        keeper.Select(0);
    }

    [Fact]
    public void Another_mode_waits_a_minute_so_the_game_can_be_reopened()
    {
        PlayStationForTekken();
        keeper.Follow(["TekkenGame"], At(0));
        keeper.Follow([], At(10));
        keeper.Follow([], At(69));
        Assert.Equal(1, keeper.Active.Id);
        keeper.Follow(["TekkenGame"], At(69));
        keeper.Follow([], At(100)); // the minute starts again
        keeper.Follow([], At(159));
        Assert.Equal(1, keeper.Active.Id);
        Assert.True(keeper.Following);
        keeper.Follow([], At(160));
        Assert.Equal(0, keeper.Active.Id);
        Assert.False(keeper.Following);
    }

    [Fact]
    public void Another_game_or_a_choice_does_not_wait()
    {
        PlayStationForTekken();
        keeper.Follow(["TekkenGame"], At(0));
        keeper.Follow([], At(10));
        keeper.Follow(["sekiro"], At(12));
        Assert.Equal(2, keeper.Active.Id);
        keeper.Follow([], At(14));
        Assert.Equal(0, keeper.Active.Id);

        keeper.Follow(["TekkenGame"], At(20));
        keeper.Follow([], At(22));
        keeper.Select(2);
        keeper.Follow([], At(24));
        Assert.Equal(2, keeper.Active.Id);
    }

    [Fact]
    public void Clicking_the_profile_in_use_changes_nothing()
    {
        LoadGames();
        keeper.Select(2);
        keeper.Follow(["TekkenGame"]);
        keeper.Select(1);
        keeper.Follow([]);
        Assert.Equal(2, keeper.Active.Id);
    }

    [Fact]
    public void Following_goes_on_until_the_removed_game_is_let_go()
    {
        LoadGames();
        keeper.Follow(["TekkenGame"]);
        keeper.RemoveGame(1, "TekkenGame");
        Assert.True(keeper.Following);
        keeper.Follow(["TekkenGame"]);
        Assert.False(keeper.Following);
        Assert.Equal(0, keeper.Active.Id);
    }

    [Fact]
    public void Newest_app_takes_over_and_gives_back()
    {
        LoadGames();
        keeper.Follow(["sekiro"]); // stays open all the time
        Assert.Equal(2, keeper.Active.Id);
        keeper.Follow(["sekiro", "TekkenGame"]);
        Assert.Equal(1, keeper.Active.Id);
        keeper.Follow(["sekiro", "TekkenGame"]);
        Assert.Equal(1, keeper.Active.Id);
        keeper.Follow(["sekiro"]);
        Assert.Equal(2, keeper.Active.Id);
        keeper.Follow([]);
        Assert.Equal(0, keeper.Active.Id);
    }

    [Fact]
    public void Reopening_a_game_works_while_another_app_stays_open()
    {
        PlayStationForTekken();
        keeper.Follow(["sekiro"], At(0));
        keeper.Follow(["sekiro", "TekkenGame"], At(2));
        keeper.Follow(["sekiro"], At(10));
        Assert.Equal(1, keeper.Active.Id);
        keeper.Follow(["sekiro"], At(70));
        Assert.Equal(2, keeper.Active.Id);
    }

    [Fact]
    public void A_choice_by_hand_stays_while_an_app_is_open()
    {
        LoadGames();
        keeper.Follow(["sekiro"]);
        keeper.Select(1);
        keeper.Follow(["sekiro"]);
        Assert.Equal(1, keeper.Active.Id);
    }

    [Fact]
    public void Picking_an_open_app_makes_its_profile_from_the_default()
    {
        PlayStationForTekken();
        keeper.Select(1);
        keeper.Pick("eldenring", "ELDEN RING", @"D:\Games\eldenring.exe");
        Assert.Equal(("ELDEN RING", "eldenring", @"D:\Games\eldenring.exe", OutputMode.Xbox), (keeper.Active.Title, keeper.Active.Game, keeper.Active.File, keeper.Current.Output));
        keeper.Follow(["eldenring"]);
        Assert.Equal("eldenring", keeper.Active.Game);
        keeper.Flush();
        Assert.Equal(@"D:\Games\eldenring.exe", Store.Load().Items[^1].File);
    }

    [Fact]
    public void Picking_an_app_that_has_a_profile_uses_it()
    {
        LoadGames();
        keeper.Pick("SEKIRO", "Something else", @"D:\sekiro.exe");
        Assert.Equal(2, keeper.Active.Id);
        Assert.Equal(3, keeper.Set.Items.Count);
        Assert.Equal(("sekiro", @"D:\sekiro.exe"), (keeper.Active.Game, keeper.Active.File));
        Assert.NotEqual("Something else", keeper.Active.Name);
    }

    [Fact]
    public void Live_shows_which_apps_are_open()
    {
        LoadGames();
        keeper.Follow(["sekiro"]);
        Assert.Equal((false, true), (keeper.IsLive(1), keeper.IsLive(2)));
        keeper.Follow([]);
        Assert.False(keeper.IsLive(2));
    }

    string Games(int id) => string.Join(" ", keeper.Set.Find(id)!.Games.Select(g => g.Name));

    [Fact]
    public void One_profile_can_have_many_games()
    {
        LoadGames();
        keeper.AddGame(1, "ff7rebirth_", @"D:\ff7.exe");
        keeper.AddGame(1, "eldenring");
        keeper.Flush();
        keeper.Load();
        Assert.Equal("TekkenGame ff7rebirth_ eldenring", Games(1));
        Assert.Equal(@"D:\ff7.exe", keeper.Set.Find(1)!.Games.ElementAt(1).File);
        foreach (var game in (string[])["TekkenGame", "FF7Rebirth_", "eldenring"])
        {
            keeper.Follow([game]);
            Assert.Equal(1, keeper.Active.Id);
            keeper.Follow([]);
            Assert.Equal(0, keeper.Active.Id);
        }
    }

    [Fact]
    public void Adding_a_game_again_only_updates_its_file()
    {
        LoadGames();
        keeper.AddGame(1, "tekkengame", @"D:\t.exe");
        Assert.Equal(new GameLink("TekkenGame", @"D:\t.exe"), Assert.Single(keeper.Set.Find(1)!.Games));
        var before = keeper.Set;
        keeper.AddGame(1, "TekkenGame");
        keeper.AddGame(1, "TekkenGame", @"D:\t.exe");
        Assert.Same(before, keeper.Set);
    }

    [Fact]
    public void Removing_one_game_keeps_the_others()
    {
        LoadGames();
        keeper.AddGame(1, "b");
        keeper.AddGame(1, "c");
        keeper.RemoveGame(1, "TekkenGame");
        Assert.Equal("b c", Games(1));
        keeper.RemoveGame(1, "C");
        Assert.Equal("b", Games(1));
    }

    [Fact]
    public void Newest_game_counts_even_if_its_profile_was_already_open()
    {
        LoadGames();
        keeper.AddGame(1, "ff7");
        keeper.Follow(["TekkenGame"]);
        keeper.Follow(["TekkenGame", "sekiro"]);
        Assert.Equal(2, keeper.Active.Id);
        keeper.Follow(["TekkenGame", "sekiro", "ff7"]);
        Assert.Equal(1, keeper.Active.Id);
        keeper.Follow(["TekkenGame", "sekiro"]); // one game of this profile is still open
        Assert.Equal(1, keeper.Active.Id);
    }

    [Fact]
    public void Removing_the_open_game_lets_go_at_once_although_others_remain()
    {
        PlayStationForTekken();
        keeper.AddGame(1, "ff7");
        keeper.Follow(["TekkenGame"], At(0));
        keeper.RemoveGame(1, "TekkenGame");
        keeper.Follow(["TekkenGame"], At(2));
        Assert.Equal(0, keeper.Active.Id);
    }

    [Fact]
    public void Another_game_of_the_same_profile_keeps_it_during_the_wait()
    {
        PlayStationForTekken();
        keeper.AddGame(1, "ff7");
        keeper.Follow(["TekkenGame"], At(0));
        keeper.Follow([], At(10));
        keeper.Follow(["ff7"], At(20));
        keeper.Follow(["ff7"], At(200));
        Assert.Equal(1, keeper.Active.Id);
        keeper.Follow([], At(210));
        Assert.Equal(1, keeper.Active.Id);
        keeper.Follow([], At(271));
        Assert.Equal(0, keeper.Active.Id);
    }

    [Fact]
    public void Games_edited_by_hand_are_cleaned()
    {
        File.WriteAllText(FilePath, """{"Selected":0,"Items":[{"Id":0,"Profile":{}},{"Id":1,"Name":"a","Game":"x","More":[{"Name":"X"},null,{"Name":" "},{"Name":"y"}]},{"Id":2,"Name":"b","Game":"Y","More":[{"Name":"z"}]},{"Id":3,"Name":"c","Game":null,"More":null}]}""");
        keeper.Load();
        Assert.Equal(["", "x y", "z", ""], keeper.Set.Items.Select(i => Games(i.Id)));
    }
}
