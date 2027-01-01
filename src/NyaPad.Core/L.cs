namespace NyaPad.Core;

/// <summary>Display language: English, or Indonesian through Settings.</summary>
public static class L
{
    public static readonly (string Code, string Name)[] Languages = [("en", "English"), ("id", "Bahasa Indonesia")];

    public static string Code { get; private set; } = "en";

    /// <summary>Unknown codes mean English.</summary>
    public static void Use(string? code) => Code = Languages.Any(l => l.Code == code) ? code! : "en";

    /// <summary>The text for the active language.</summary>
    public static string T(string en, string id) => Code == "id" ? id : en;
}
