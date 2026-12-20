using TweakSafe.App.Mvvm;
using TweakSafe.Core.Localization;

namespace TweakSafe.App.ViewModels;

public enum Page { Tweaks, History, About }

/// <summary>An entry in the left menu: a category, "all", history or about.</summary>
public sealed class NavItemViewModel : ObservableObject
{
    public NavItemViewModel(string key, string glyph, Page page, string? category)
    {
        Key = key;
        Glyph = glyph;
        Page = page;
        Category = category;
        Loc.Instance.PropertyChanged += (_, _) => Raise(nameof(Name));
    }

    public string Key { get; }
    public string Glyph { get; }
    public Page Page { get; }
    /// <summary>The tweak category shown, or null for "all".</summary>
    public string? Category { get; }
    public string Name => Loc.Instance[Key];

    private int _count;
    public int Count { get => _count; set => Set(ref _count, value); }
}
