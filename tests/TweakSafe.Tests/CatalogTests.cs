using TweakSafe.Core.Catalog;
using TweakSafe.Core.Localization;
using TweakSafe.Core.Model;
using TweakSafe.Core.Safety;

namespace TweakSafe.Tests;

/// <summary>Guards every tweak file in the repository. A broken or unsafe tweak fails the build.</summary>
public class CatalogTests
{
    private static readonly TweakCatalog Catalog = TweakCatalog.LoadEmbedded();

    [Fact]
    public void All_tweak_files_load_without_errors() =>
        Assert.True(Catalog.Errors.Count == 0, string.Join(Environment.NewLine, Catalog.Errors));

    [Fact]
    public void Catalog_has_a_useful_number_of_tweaks() =>
        Assert.True(Catalog.Tweaks.Count >= 40, $"only {Catalog.Tweaks.Count} tweaks loaded");

    [Fact]
    public void Every_category_has_tweaks() =>
        Assert.All(TweakCatalog.Categories, c => Assert.Contains(Catalog.Tweaks, t => t.Category == c));

    [Fact]
    public void No_tweak_touches_a_blocked_area()
    {
        foreach (var t in Catalog.Tweaks)
        foreach (var c in t.Changes)
            Assert.True(SafetyGuard.WhyBlocked(c.Key, c.Name) is null, $"{t.Id} touches {c.Key}\\{c.Name}");
    }

    [Fact]
    public void Every_moderate_tweak_explains_why_in_every_language()
    {
        foreach (var t in Catalog.Tweaks.Where(t => t.Risk == RiskLevel.Moderate))
        foreach (var lang in Languages.All)
            Assert.False(string.IsNullOrWhiteSpace(t.Text(lang.Code).WhyModerate), $"{t.Id} [{lang.Code}]");
    }

    [Fact]
    public void No_two_tweaks_change_the_same_value()
    {
        var dupes = Catalog.Tweaks
            .SelectMany(t => t.Changes.Select(c => (c.Key, Name: c.Name.ToUpperInvariant(), t.Id)))
            .GroupBy(x => (x.Key, x.Name))
            .Where(g => g.Count() > 1)
            .Select(g => $"{g.Key.Key}\\{g.Key.Name}: {string.Join(", ", g.Select(x => x.Id))}");
        Assert.Empty(dupes);
    }

    [Fact]
    public void Ids_match_file_location()
    {
        foreach (var t in Catalog.Tweaks)
            Assert.StartsWith(t.Category + ".", t.Id);
    }

    [Fact]
    public void Ui_strings_exist_in_every_language()
    {
        var english = Loc.LoadTable("en").Keys.ToHashSet();
        foreach (var lang in Languages.All)
        {
            var keys = Loc.LoadTable(lang.Code).Keys.ToHashSet();
            Assert.Empty(english.Except(keys));
            Assert.Empty(keys.Except(english));
        }
    }

    [Fact]
    public void Placeholders_match_across_languages()
    {
        var en = Loc.LoadTable("en");
        foreach (var lang in Languages.All)
        foreach (var (key, text) in Loc.LoadTable(lang.Code))
            Assert.True(CountPlaceholders(text) == CountPlaceholders(en[key]), $"{lang.Code}:{key}");
    }

    private static int CountPlaceholders(string s) =>
        System.Text.RegularExpressions.Regex.Matches(s, @"\{\d\}").Select(m => m.Value).Distinct().Count();

    [Theory]
    [InlineData("advanced")]
    [InlineData("dangerous")]
    public void Risk_levels_above_moderate_are_rejected(string risk)
    {
        var json = Sample.Replace("\"safe\"", $"\"{risk}\"");
        Assert.Throws<FormatException>(() => TweakCatalog.Parse(json));
    }

    [Theory]
    [InlineData(@"HKLM\\SOFTWARE\\Policies\\Microsoft\\Windows Defender", "DisableAntiSpyware")]
    [InlineData(@"HKLM\\SOFTWARE\\Policies\\Microsoft\\Windows\\WindowsUpdate\\AU", "NoAutoUpdate")]
    [InlineData(@"HKLM\\SYSTEM\\CurrentControlSet\\Services\\WinDefend", "Start")]
    [InlineData(@"HKLM\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Policies\\System", "EnableLUA")]
    [InlineData(@"HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Run", "Evil")]
    public void Tweaks_that_touch_protected_areas_are_rejected(string key, string name)
    {
        var json = Sample.Replace(@"HKCU\\Software\\Test", key).Replace("\"Value\"", $"\"{name}\"");
        Assert.ThrowsAny<Exception>(() => TweakCatalog.Parse(json));
    }

    [Fact]
    public void Moderate_without_reason_is_rejected()
    {
        var json = Sample.Replace("\"safe\"", "\"moderate\"");
        var ex = Assert.Throws<FormatException>(() => TweakCatalog.Parse(json));
        Assert.Contains("whyModerate", ex.Message);
    }

    [Fact]
    public void Sample_is_valid() => Assert.Equal("privacy.sample", TweakCatalog.Parse(Sample).Id);

    internal const string Sample = """
    {
      "id": "privacy.sample", "category": "privacy", "risk": "safe",
      "changes": [ { "key": "HKCU\\Software\\Test", "name": "Value", "type": "dword", "value": 0, "default": 1 } ],
      "text": {
        "pt-BR": { "title": "t", "description": "d" }, "en": { "title": "t", "description": "d" },
        "es": { "title": "t", "description": "d" }, "ja": { "title": "t", "description": "d" },
        "tl": { "title": "t", "description": "d" }
      }
    }
    """;
}
