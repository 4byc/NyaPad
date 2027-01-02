using System.Text.Json;

namespace NyaPad.Core;

public sealed record Release(Version Version, string Page);

public enum UpdateStep { None, Checking, Current, Found, Failed }

/// <summary>Asks GitHub for the newest release. It only tells: nothing is downloaded or installed.</summary>
/// <param name="current">This version, like 1.3.0.</param>
/// <param name="fetch">Gets GitHub's answer.</param>
public sealed class Updates(string current, Func<Task<string>> fetch, Action<string>? log = null)
{
    public const string Latest = "https://api.github.com/repos/4byc/NyaPad/releases/latest";
    const string Pages = "https://github.com/4byc/NyaPad/releases/";

    public UpdateStep Step { get; private set; }

    /// <summary>The newer release, or null.</summary>
    public Release? Found { get; private set; }

    public async Task Check()
    {
        if (Step == UpdateStep.Checking) return;
        Step = UpdateStep.Checking;
        try
        {
            var latest = Parse(await fetch());
            Found = latest.Version > Version.Parse(current) ? latest : null;
            Step = Found != null ? UpdateStep.Found : UpdateStep.Current;
        }
        catch (Exception e) // offline, blocked or a strange answer: nothing that may stop NyaPad
        {
            log?.Invoke($"Update check: {e.GetType().Name}: {e.Message}");
            Step = UpdateStep.Failed;
        }
    }

    // The page is opened later, so it must be ours
    static Release Parse(string json)
    {
        using var answer = JsonDocument.Parse(json);
        var (tag, page) = (answer.RootElement.GetProperty("tag_name").GetString(), answer.RootElement.GetProperty("html_url").GetString());
        if (page?.StartsWith(Pages, StringComparison.Ordinal) != true || !Version.TryParse(tag?.TrimStart('v'), out var version)) throw new FormatException("unexpected answer");
        return new Release(version, page);
    }
}
