using System.ComponentModel;
using System.Text.Json;

namespace TweakSafe.Core.Localization;

/// <summary>
/// Interface strings. XAML binds to <c>Loc.Instance[key]</c>; changing <see cref="Language"/>
/// refreshes every bound text at once. Missing keys fall back to English, then to the key itself.
/// </summary>
public sealed class Loc : INotifyPropertyChanged
{
    public static Loc Instance { get; } = new();

    private readonly Dictionary<string, IReadOnlyDictionary<string, string>> _tables = [];
    private string _language = Languages.Default;

    public event PropertyChangedEventHandler? PropertyChanged;

    private Loc()
    {
        foreach (var lang in Languages.All)
            _tables[lang.Code] = LoadTable(lang.Code);
    }

    public string Language
    {
        get => _language;
        set
        {
            var code = Languages.All.Any(l => l.Code == value) ? value : Languages.Default;
            if (code == _language) return;
            _language = code;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Language)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        }
    }

    public string this[string key] => Get(_language, key);

    public string Format(string key, params object[] args) => string.Format(this[key], args);

    public string Get(string language, string key) =>
        _tables.TryGetValue(language, out var t) && t.TryGetValue(key, out var s) ? s
        : _tables["en"].TryGetValue(key, out var en) ? en
        : key;

    internal IReadOnlyDictionary<string, string> Table(string language) => _tables[language];

    internal static IReadOnlyDictionary<string, string> LoadTable(string code)
    {
        using var s = typeof(Loc).Assembly.GetManifestResourceStream($"lang:{code}.json")
                      ?? throw new InvalidOperationException($"Missing Localization/{code}.json");
        return JsonSerializer.Deserialize<Dictionary<string, string>>(s,
                   new JsonSerializerOptions { ReadCommentHandling = JsonCommentHandling.Skip })
               ?? [];
    }
}
