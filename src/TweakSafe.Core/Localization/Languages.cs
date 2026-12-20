namespace TweakSafe.Core.Localization;

public sealed record Language(string Code, string NativeName);

public static class Languages
{
    public const string Default = "pt-BR";

    /// <summary>
    /// Supported languages. To add one: add it here, add Localization/&lt;code&gt;.json,
    /// and add a "&lt;code&gt;" block to every tweak. The tests list anything missing.
    /// </summary>
    public static readonly IReadOnlyList<Language> All =
    [
        new("pt-BR", "Português (Brasil)"),
        new("en", "English"),
        new("es", "Español"),
        new("ja", "日本語"),
        new("tl", "Tagalog"),
    ];
}
