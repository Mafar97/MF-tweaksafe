using TweakSafe.App.Mvvm;
using TweakSafe.Core.Localization;
using TweakSafe.Core.Model;

namespace TweakSafe.App.ViewModels;

/// <summary>One card in the list. <see cref="IsChecked"/> is what the user wants; <see cref="State"/> is what Windows has.</summary>
public sealed class TweakItemViewModel : ObservableObject
{
    private static Loc L => Loc.Instance;
    private TweakState _state;
    private bool _isChecked;

    public TweakItemViewModel(Tweak tweak, TweakState state, int order)
    {
        Tweak = tweak;
        Order = order;
        _state = state;
        _isChecked = state == TweakState.On;
        L.PropertyChanged += (_, _) => RaiseTexts();
    }

    public event EventHandler? PendingChanged;

    public Tweak Tweak { get; }
    /// <summary>Position in the catalog (category, then risk, then id). Used as the list's sort key.</summary>
    public int Order { get; }
    public bool IsModerate => Tweak.Risk == RiskLevel.Moderate;
    public bool IsRecommended => Tweak.Recommended;
    public bool IsSupported => _state != TweakState.Unsupported;
    public bool NeedsAdmin => Tweak.NeedsAdmin;

    public TweakState State
    {
        get => _state;
        set
        {
            if (!Set(ref _state, value)) return;
            Raise(nameof(IsSupported));
            RaiseStatus();
        }
    }

    public bool IsChecked
    {
        get => _isChecked;
        set
        {
            if (!IsSupported || !Set(ref _isChecked, value)) return;
            RaiseStatus();
            PendingChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>True when the switch differs from what Windows has now.</summary>
    public bool IsPending => IsSupported && (_isChecked ? _state != TweakState.On : _state != TweakState.Off);

    /// <summary>Puts the switch back to what Windows has, without raising PendingChanged.</summary>
    public void ResetToActual()
    {
        _isChecked = _state == TweakState.On;
        Raise(nameof(IsChecked));
        RaiseStatus();
    }

    public string Title => Tweak.Text(L.Language).Title;
    public string Description => Tweak.Text(L.Language).Description;
    public string? WhyModerate => Tweak.Text(L.Language).WhyModerate;
    public string RiskText => L[IsModerate ? "risk.moderate" : "risk.safe"];
    public string RiskTooltip => IsModerate ? $"{L["risk.whyModerate"]} {WhyModerate}" : L["risk.safe.tip"];

    public string? RestartText => Tweak.Restart switch
    {
        RestartRequirement.Explorer => L["restart.explorer"],
        RestartRequirement.SignOut => L["restart.signout"],
        RestartRequirement.Reboot => L["restart.reboot"],
        _ => null,
    };

    public string StatusText => IsPending
        ? L[_isChecked ? "state.willEnable" : "state.willDisable"]
        : _state switch
        {
            TweakState.On => L["state.on"],
            TweakState.Partial => L["state.partial"],
            TweakState.Unsupported => L["state.unsupported"],
            _ => L["state.off"],
        };

    /// <summary>Text the screen reader announces for the switch.</summary>
    public string AccessibleName => $"{Title}. {RiskText}. {StatusText}";

    /// <summary>Used by the search box: matches title, description and reason in the current language.</summary>
    public bool Matches(string query) =>
        query.Length == 0 ||
        Title.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
        Description.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
        (WhyModerate?.Contains(query, StringComparison.CurrentCultureIgnoreCase) ?? false) ||
        Tweak.Id.Contains(query, StringComparison.OrdinalIgnoreCase);

    private void RaiseStatus()
    {
        Raise(nameof(IsPending));
        Raise(nameof(StatusText));
        Raise(nameof(AccessibleName));
    }

    private void RaiseTexts()
    {
        foreach (var p in new[] { nameof(Title), nameof(Description), nameof(WhyModerate), nameof(RiskText),
                                   nameof(RiskTooltip), nameof(RestartText), nameof(StatusText), nameof(AccessibleName) })
            Raise(p);
    }
}
