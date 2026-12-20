using System.Reflection;
using System.Text.Json;
using TweakSafe.Core.Localization;
using TweakSafe.Core.Model;
using TweakSafe.Core.Safety;

namespace TweakSafe.Core.Catalog;

/// <summary>
/// Loads every tweak JSON embedded in the app and validates it. A tweak with any
/// problem (unknown category, blocked key, missing translation, missing "why moderate")
/// is rejected and reported, never half-loaded.
/// </summary>
public sealed class TweakCatalog
{
    /// <summary>Categories in display order. A tweak's "category" must be one of these.</summary>
    public static readonly IReadOnlyList<string> Categories =
        ["privacy", "ads", "start", "taskbar", "explorer", "performance", "gaming"];

    public IReadOnlyList<Tweak> Tweaks { get; }
    public IReadOnlyList<string> Errors { get; }

    private TweakCatalog(IReadOnlyList<Tweak> tweaks, IReadOnlyList<string> errors)
    {
        Tweaks = tweaks;
        Errors = errors;
    }

    public static TweakCatalog LoadEmbedded()
    {
        var asm = typeof(TweakCatalog).Assembly;
        var files = asm.GetManifestResourceNames()
            .Where(n => n.StartsWith("tweak:", StringComparison.Ordinal))
            .OrderBy(n => n, StringComparer.Ordinal)
            .Select(n => (n["tweak:".Length..], Read(asm, n)));
        return Load(files);
    }

    public static TweakCatalog Load(IEnumerable<(string FileName, string Json)> files)
    {
        var tweaks = new List<Tweak>();
        var errors = new List<string>();
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (fileName, json) in files)
        {
            try
            {
                var tweak = Parse(json);
                if (!ids.Add(tweak.Id))
                    throw new FormatException($"duplicate id '{tweak.Id}'");
                tweaks.Add(tweak);
            }
            catch (Exception ex) when (ex is FormatException or JsonException or BlockedChangeException)
            {
                errors.Add($"{fileName}: {ex.Message}");
            }
        }

        var ordered = tweaks
            .OrderBy(t => IndexOf(Categories, t.Category))
            .ThenBy(t => t.Risk)
            .ThenBy(t => t.Id, StringComparer.Ordinal)
            .ToList();
        return new TweakCatalog(ordered, errors);
    }

    internal static Tweak Parse(string json)
    {
        var f = JsonSerializer.Deserialize<TweakFile>(json, TweakFile.Options)
                ?? throw new FormatException("empty file");

        var id = Required(f.Id, "id");
        var category = Required(f.Category, "category");
        if (!Categories.Contains(category))
            throw new FormatException($"unknown category '{category}'");

        var risk = Required(f.Risk, "risk").ToLowerInvariant() switch
        {
            "safe" => RiskLevel.Safe,
            "moderate" => RiskLevel.Moderate,
            var r => throw new FormatException($"risk must be 'safe' or 'moderate', not '{r}'. TweakSafe has no advanced tweaks."),
        };
        if (f.Recommended && risk != RiskLevel.Safe)
            throw new FormatException("only safe tweaks can be recommended");

        var restart = (f.Restart ?? "none").ToLowerInvariant() switch
        {
            "none" => RestartRequirement.None,
            "explorer" => RestartRequirement.Explorer,
            "signout" => RestartRequirement.SignOut,
            "reboot" => RestartRequirement.Reboot,
            var r => throw new FormatException($"unknown restart '{r}'"),
        };

        if (f.Changes is not { Count: > 0 })
            throw new FormatException("a tweak needs at least one change");
        var changes = f.Changes.Select(ParseChange).ToList();
        if (changes.DistinctBy(c => (c.Key, c.Name.ToUpperInvariant())).Count() != changes.Count)
            throw new FormatException("the same value is listed twice");

        if (f.Text is null)
            throw new FormatException("missing text");
        var texts = new Dictionary<string, TweakText>();
        foreach (var lang in Languages.All)
        {
            if (!f.Text.TryGetValue(lang.Code, out var t))
                throw new FormatException($"missing text for '{lang.Code}'");
            var why = string.IsNullOrWhiteSpace(t.WhyModerate) ? null : t.WhyModerate.Trim();
            if (risk == RiskLevel.Moderate && why is null)
                throw new FormatException($"moderate tweak needs 'whyModerate' in '{lang.Code}'");
            if (risk == RiskLevel.Safe && why is not null)
                throw new FormatException($"safe tweak must not have 'whyModerate' ('{lang.Code}')");
            texts[lang.Code] = new TweakText(
                Required(t.Title, $"text.{lang.Code}.title"),
                Required(t.Description, $"text.{lang.Code}.description"),
                why);
        }
        var extra = f.Text.Keys.Except(Languages.All.Select(l => l.Code)).FirstOrDefault();
        if (extra is not null)
            throw new FormatException($"unknown language '{extra}'");

        return new Tweak(
            id, category, risk,
            f.Windows?.MinBuild ?? 10240,
            f.Windows?.MaxBuild,
            restart, changes, texts, f.Recommended);
    }

    private static RegistryChange ParseChange(ChangeFile c)
    {
        var key = RegKeyPath.Parse(Required(c.Key, "changes[].key"));
        var name = c.Name ?? throw new FormatException("changes[].name is required (use \"\" for the default value)");
        SafetyGuard.EnsureAllowed(key, name);

        var kind = Required(c.Type, "changes[].type").ToLowerInvariant() switch
        {
            "dword" => RegValueKind.DWord,
            "qword" => RegValueKind.QWord,
            "string" => RegValueKind.String,
            "expandstring" => RegValueKind.ExpandString,
            var t => throw new FormatException($"unsupported type '{t}'"),
        };

        var target = ParseValue(kind, c.Value, "value")
                     ?? throw new FormatException($"{key}\\{name}: 'value' is required");
        var def = ParseValue(kind, c.Default, "default");
        if (def == target)
            throw new FormatException($"{key}\\{name}: 'value' equals 'default', the tweak would do nothing");
        return new RegistryChange(key, name, target, def);
    }

    private static RegValue? ParseValue(RegValueKind kind, JsonElement e, string field)
    {
        if (e.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
            return null;
        try
        {
            return kind switch
            {
                RegValueKind.DWord => RegValue.DWord(e.GetUInt32()),
                RegValueKind.QWord => RegValue.QWord(e.GetUInt64()),
                RegValueKind.String => RegValue.String(e.GetString()!),
                _ => RegValue.ExpandString(e.GetString()!),
            };
        }
        catch (Exception ex) when (ex is InvalidOperationException or FormatException)
        {
            throw new FormatException($"'{field}' does not match type {kind}");
        }
    }

    private static string Required(string? s, string field) =>
        string.IsNullOrWhiteSpace(s) ? throw new FormatException($"'{field}' is required") : s.Trim();

    private static int IndexOf(IReadOnlyList<string> list, string item)
    {
        for (var i = 0; i < list.Count; i++)
            if (list[i] == item) return i;
        return int.MaxValue;
    }

    private static string Read(Assembly asm, string name)
    {
        using var s = asm.GetManifestResourceStream(name)!;
        using var r = new StreamReader(s);
        return r.ReadToEnd();
    }
}
