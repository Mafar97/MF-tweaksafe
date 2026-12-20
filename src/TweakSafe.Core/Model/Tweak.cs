namespace TweakSafe.Core.Model;

/// <summary>One registry value that a tweak sets.</summary>
/// <param name="Key">The key that holds the value.</param>
/// <param name="Name">The value name. Empty string means the key's "(Default)" value.</param>
/// <param name="Target">The value written when the tweak is turned on.</param>
/// <param name="Default">Windows' own value, used to turn the tweak off when no snapshot exists. Null means "value absent".</param>
public sealed record RegistryChange(RegKeyPath Key, string Name, RegValue Target, RegValue? Default)
{
    public string DisplayName => Name.Length == 0 ? "(Default)" : Name;
}

/// <summary>Text for one language.</summary>
public sealed record TweakText(string Title, string Description, string? WhyModerate);

/// <summary>
/// A reversible setting. Tweaks are data, not code: each one is a JSON file in
/// <c>src/TweakSafe.Core/Tweaks/&lt;category&gt;/</c>, loaded by <see cref="Catalog.TweakCatalog"/>.
/// </summary>
public sealed record Tweak(
    string Id,
    string Category,
    RiskLevel Risk,
    int MinBuild,
    int? MaxBuild,
    RestartRequirement Restart,
    IReadOnlyList<RegistryChange> Changes,
    IReadOnlyDictionary<string, TweakText> Texts,
    bool Recommended)
{
    public bool SupportsBuild(int build) => build >= MinBuild && (MaxBuild is null || build <= MaxBuild);

    /// <summary>Text in <paramref name="language"/>, falling back to English, then Portuguese.</summary>
    public TweakText Text(string language) =>
        Texts.TryGetValue(language, out var t) ? t
        : Texts.TryGetValue("en", out var en) ? en
        : Texts["pt-BR"];

    public bool NeedsAdmin => Changes.Any(c => c.Key.Hive == RegHive.LocalMachine);
}
