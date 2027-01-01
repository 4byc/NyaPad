using System.Text.RegularExpressions;
using NyaPad.Core;

namespace NyaPad.Tests;

/// <summary>The language is global, so these never run next to other tests.</summary>
[CollectionDefinition("language", DisableParallelization = true)]
public class LanguageCollection;

[Collection("language")]
public sealed class LanguageTests : IDisposable
{
    public void Dispose() => L.Use("en");

    [Fact]
    public void Starts_in_English() => Assert.Equal("yes", L.T("yes", "ya"));

    [Fact]
    public void Indonesian_can_be_chosen()
    {
        L.Use("id");
        Assert.Equal("ya", L.T("yes", "ya"));
        Assert.Contains("Siap main", NyaMood.Say(new EngineStatus(EngineState.Running, Pad: new PadInfo(1, "DS4", "A", true))));
    }

    [Theory]
    [InlineData("xx")]
    [InlineData(null)]
    public void Unknown_language_is_English(string? code)
    {
        L.Use("id");
        L.Use(code);
        Assert.Equal("en", L.Code);
    }

    [Fact]
    public void Settings_from_before_the_choice_existed_are_English()
    {
        var file = Path.GetTempFileName();
        File.WriteAllText(file, """{ "SetupDone": true, "TrayHintShown": true }""");
        var settings = AppSettings.Load(file);
        File.Delete(file);
        Assert.True(settings.SetupDone);
        Assert.Equal("en", settings.Language);
    }
}
