using System.Collections.ObjectModel;
using System.IO;
using System.ComponentModel;
using System.Windows.Data;
using System.Windows.Input;
using TweakSafe.App.Mvvm;
using TweakSafe.App.Services;
using TweakSafe.Core.Catalog;
using TweakSafe.Core.Engine;
using TweakSafe.Core.Localization;
using TweakSafe.Core.Model;
using TweakSafe.Core.Platform;

namespace TweakSafe.App.ViewModels;

public enum BannerKind { None, Success, Info, Error }

public sealed class MainViewModel : ObservableObject
{
    public const string GitHubUrl = "https://github.com/Mafar97/MF-tweaksafe";
    private static Loc L => Loc.Instance;

    private readonly TweakEngine _engine;
    private readonly AppSettings _settings;
    private readonly IDialogs _dialogs;
    private readonly IReadOnlyList<Tweak> _catalog;
    private readonly Dictionary<string, Tweak> _byId;

    public MainViewModel(IDialogs dialogs)
    {
        _dialogs = dialogs;
        SnapshotStore.MigrateLegacyFolder();
        _settings = AppSettings.Load();
        L.Language = _settings.Language;
        _safeOnly = _settings.SafeOnly;

        var catalog = TweakCatalog.LoadEmbedded();
        _catalog = catalog.Tweaks;
        _byId = _catalog.ToDictionary(t => t.Id, StringComparer.OrdinalIgnoreCase);
        _engine = new TweakEngine(new WindowsRegistry(), new SnapshotStore(SnapshotStore.DefaultFolder), WindowsInfo.Build);

        Tweaks = new ObservableCollection<TweakItemViewModel>(
            _catalog.Select((t, i) => new TweakItemViewModel(t, _engine.GetState(t), i)));
        foreach (var t in Tweaks)
            t.PendingChanged += (_, _) => RaisePending();

        NavItems =
        [
            new("nav.all", "\uE71D", Page.Tweaks, null),
            new("category.privacy", "\uE72E", Page.Tweaks, "privacy"),
            new("category.ads", "\uE8D7", Page.Tweaks, "ads"),
            new("category.start", "\uE721", Page.Tweaks, "start"),
            new("category.taskbar", "\uE75B", Page.Tweaks, "taskbar"),
            new("category.explorer", "\uEC50", Page.Tweaks, "explorer"),
            new("category.performance", "\uEC4A", Page.Tweaks, "performance"),
            new("category.gaming", "\uE7FC", Page.Tweaks, "gaming"),
        ];
        FooterNavItems =
        [
            new("nav.history", "\uE81C", Page.History, null),
            new("nav.about", "\uE946", Page.About, null),
        ];
        _selectedNav = NavItems[0];

        TweaksView = CollectionViewSource.GetDefaultView(Tweaks);
        TweaksView.Filter = o => o is TweakItemViewModel t && IsVisible(t);
        // Tweaks that don't apply to this Windows version go to the end of the list.
        // The sort is not stable, so the catalog order is the second key.
        TweaksView.SortDescriptions.Add(new SortDescription(nameof(TweakItemViewModel.IsSupported), ListSortDirection.Descending));
        TweaksView.SortDescriptions.Add(new SortDescription(nameof(TweakItemViewModel.Order), ListSortDirection.Ascending));
        if (TweaksView is ListCollectionView lcv) lcv.IsLiveSorting = false;
        UpdateCounts();
        LoadHistory();

        SelectRecommendedCommand = new RelayCommand(SelectRecommended, () => !IsBusy);
        DiscardCommand = new RelayCommand(Discard, () => PendingCount > 0 && !IsBusy);
        ReviewCommand = new RelayCommand(async () => await ReviewAndApplyAsync(), () => PendingCount > 0 && !IsBusy);
        UndoLastCommand = new RelayCommand(async () => await UndoAsync(_lastSnapshot!), () => _lastSnapshot is not null && !IsBusy);
        UndoSnapshotCommand = new RelayCommand(async p => { if (p is SnapshotItemViewModel s) await UndoAsync(s.Snapshot); }, _ => !IsBusy);
        UndoAllCommand = new RelayCommand(async () => await UndoAllAsync(), () => History.Any(h => h.CanUndo) && !IsBusy);
        RestartExplorerCommand = new RelayCommand(async () => await RestartExplorerAsync(), () => !IsBusy);
        DismissBannerCommand = new RelayCommand(() => SetBanner(BannerKind.None, ""));
        OpenBackupsCommand = new RelayCommand(() => ExplorerService.OpenFolder(_engine.Store.Folder));
        OpenGitHubCommand = new RelayCommand(() => ExplorerService.OpenUrl(GitHubUrl));
        ClearSearchCommand = new RelayCommand(() => SearchText = "");
        InstallUpdateCommand = new RelayCommand(async () => await InstallUpdateAsync(), () => _update is not null && !IsBusy);
        CheckUpdatesCommand = new RelayCommand(async () => await CheckUpdatesAsync(silent: false), () => !IsBusy && !_checkingUpdates);
        OpenReleaseNotesCommand = new RelayCommand(() => { if (_update is not null) ExplorerService.OpenUrl(_update.PageUrl); });

        UpdateService.CleanUpOldVersion();
        if (_settings.CheckForUpdates)
            _ = CheckUpdatesAsync(silent: true);

        if (!_settings.FirstRunDone)
        {
            SetBanner(BannerKind.Info, L["info.welcome"], L["info.welcomeDetail"]);
            _settings.FirstRunDone = true;
            _settings.Save();
        }
        if (catalog.Errors.Count > 0)
            SetBanner(BannerKind.Error, L["catalog.errors"] + "\n" + string.Join("\n", catalog.Errors));

        L.PropertyChanged += (_, _) =>
        {
            RaisePending();
            LoadHistory();
            Raise(nameof(WindowsBuildText));
            Raise(nameof(UpdateText));
        };
    }

    // ---------- Collections ----------

    public ObservableCollection<TweakItemViewModel> Tweaks { get; }
    public ICollectionView TweaksView { get; }
    public IReadOnlyList<NavItemViewModel> NavItems { get; }
    public IReadOnlyList<NavItemViewModel> FooterNavItems { get; }
    public ObservableCollection<SnapshotItemViewModel> History { get; } = [];
    public IReadOnlyList<Language> Languages => Core.Localization.Languages.All;

    // ---------- Navigation and filters ----------

    private NavItemViewModel _selectedNav;
    public NavItemViewModel SelectedNav
    {
        get => _selectedNav;
        set
        {
            if (value is null || !Set(ref _selectedNav, value)) return;
            Raise(nameof(CurrentPage));
            Raise(nameof(PageTitle));
            Raise(nameof(IsTweaksPage));
            Raise(nameof(IsHistoryPage));
            Raise(nameof(IsAboutPage));
            RefreshView();
        }
    }

    public Page CurrentPage => _selectedNav.Page;
    public bool IsTweaksPage => CurrentPage == Page.Tweaks;
    public bool IsHistoryPage => CurrentPage == Page.History;
    public bool IsAboutPage => CurrentPage == Page.About;
    public string PageTitle => _selectedNav.Name;

    private string _searchText = "";
    public string SearchText
    {
        get => _searchText;
        set { if (Set(ref _searchText, value ?? "")) RefreshView(); }
    }

    private bool _safeOnly;
    public bool SafeOnly
    {
        get => _safeOnly;
        set
        {
            if (!Set(ref _safeOnly, value)) return;
            _settings.SafeOnly = value;
            _settings.Save();
            RefreshView();
        }
    }

    public Language SelectedLanguage
    {
        get => Languages.First(l => l.Code == L.Language);
        set
        {
            if (value is null || value.Code == L.Language) return;
            L.Language = value.Code;
            _settings.Language = value.Code;
            _settings.Save();
            Raise();
            Raise(nameof(PageTitle));
            RefreshView();
        }
    }

    private bool IsVisible(TweakItemViewModel t) =>
        (_selectedNav.Category is null || t.Tweak.Category == _selectedNav.Category) &&
        (!_safeOnly || !t.IsModerate || t.State == TweakState.On || t.IsPending) &&
        t.Matches(_searchText.Trim());

    public int VisibleCount => Tweaks.Count(IsVisible);
    public string VisibleCountText => L.Format("list.count", VisibleCount);
    public bool IsListEmpty => VisibleCount == 0;

    private void RefreshView()
    {
        TweaksView.Refresh();
        Raise(nameof(VisibleCount));
        Raise(nameof(VisibleCountText));
        Raise(nameof(IsListEmpty));
    }

    private void UpdateCounts()
    {
        foreach (var n in NavItems)
            n.Count = Tweaks.Count(t => n.Category is null || t.Tweak.Category == n.Category);
    }

    // ---------- Pending changes ----------

    public int PendingCount => Tweaks.Count(t => t.IsPending);
    public bool HasPending => PendingCount > 0;
    public string PendingText => PendingCount == 1 ? L["pending.one"] : L.Format("pending.many", PendingCount);

    private void RaisePending()
    {
        Raise(nameof(PendingCount));
        Raise(nameof(HasPending));
        Raise(nameof(PendingText));
        CommandManager.InvalidateRequerySuggested();
    }

    private void SelectRecommended()
    {
        var changed = 0;
        foreach (var t in Tweaks.Where(t => t.IsRecommended && t.IsSupported && !t.IsChecked))
        {
            t.IsChecked = true;
            changed++;
        }
        if (changed == 0)
            SetBanner(BannerKind.Info, L["info.allRecommended"]);
        else
            SetBanner(BannerKind.Info, L.Format("info.recommendedSelected", changed), L["pending.hint"]);
    }

    private void Discard()
    {
        foreach (var t in Tweaks) t.ResetToActual();
        RaisePending();
        RefreshView();
    }

    // ---------- Busy state and banner ----------

    private bool _isBusy;
    public bool IsBusy { get => _isBusy; private set { if (Set(ref _isBusy, value)) CommandManager.InvalidateRequerySuggested(); } }

    private string _busyText = "";
    public string BusyText { get => _busyText; private set => Set(ref _busyText, value); }

    private BannerKind _bannerKind;
    public BannerKind BannerKind { get => _bannerKind; private set { Set(ref _bannerKind, value); Raise(nameof(HasBanner)); } }
    public bool HasBanner => _bannerKind != BannerKind.None;

    private string _bannerText = "";
    public string BannerText { get => _bannerText; private set => Set(ref _bannerText, value); }

    private string _bannerDetail = "";
    public string BannerDetail { get => _bannerDetail; private set => Set(ref _bannerDetail, value); }

    private Snapshot? _lastSnapshot;
    public bool BannerCanUndo => _lastSnapshot is not null && _bannerKind == BannerKind.Success;

    private bool _bannerShowsExplorer;
    public bool BannerShowsExplorer { get => _bannerShowsExplorer; private set => Set(ref _bannerShowsExplorer, value); }

    private void SetBanner(BannerKind kind, string text, string detail = "", Snapshot? undoable = null, bool explorer = false)
    {
        _lastSnapshot = undoable;
        BannerKind = kind;
        BannerText = text;
        BannerDetail = detail;
        BannerShowsExplorer = explorer;
        Raise(nameof(BannerCanUndo));
        CommandManager.InvalidateRequerySuggested();
    }

    // ---------- Apply, undo ----------

    public ICommand SelectRecommendedCommand { get; }
    public ICommand DiscardCommand { get; }
    public ICommand ReviewCommand { get; }
    public ICommand UndoLastCommand { get; }
    public ICommand UndoSnapshotCommand { get; }
    public ICommand UndoAllCommand { get; }
    public ICommand RestartExplorerCommand { get; }
    public ICommand DismissBannerCommand { get; }
    public ICommand OpenBackupsCommand { get; }
    public ICommand OpenGitHubCommand { get; }
    public ICommand ClearSearchCommand { get; }

    private async Task ReviewAndApplyAsync()
    {
        var actions = Tweaks.Where(t => t.IsPending).Select(t => new TweakAction(t.Tweak, t.IsChecked)).ToList();
        IReadOnlyList<PlannedChange> plan;
        try
        {
            plan = _engine.Plan(actions);
        }
        catch (InvalidOperationException ex)
        {
            SetBanner(BannerKind.Error, L.Format("error.unexpected", ex.Message));
            return;
        }

        if (plan.Count == 0)
        {
            RefreshStates();
            SetBanner(BannerKind.Info, L["review.nothing"]);
            return;
        }

        var rows = plan.Select(p => new ReviewRow(
            _byId[p.TweakId].Text(L.Language).Title,
            _byId[p.TweakId].Risk == RiskLevel.Moderate,
            p.Key.ToString(), p.DisplayName,
            p.Current?.ToString() ?? L["review.absent"],
            p.New?.ToString() ?? L["review.absent"])).ToList();
        var tweakCount = actions.Count(a => plan.Any(p => p.TweakId == a.Tweak.Id));
        var decision = _dialogs.Review(rows, tweakCount, _settings.CreateRestorePoint);
        if (decision is null) return;
        _settings.CreateRestorePoint = decision.CreateRestorePoint;
        _settings.Save();

        IsBusy = true;
        try
        {
            var rpNote = "";
            if (decision.CreateRestorePoint)
            {
                BusyText = L["busy.restorePoint"];
                var (outcome, detail) = await RestorePointService.CreateAsync("MFR TweakSafe");
                if (outcome == RestorePointOutcome.Failed && !_dialogs.Confirm(L.Format("rp.failed", detail)))
                    return;
                rpNote = outcome switch
                {
                    RestorePointOutcome.Created => L["rp.created"],
                    RestorePointOutcome.SkippedRecent => L["rp.skipped"],
                    _ => "",
                };
            }

            BusyText = L["busy.applying"];
            var result = await Task.Run(() => _engine.Apply(actions));
            ShowResult(result, L.Format("result.applied", plan.Count), rpNote, offerUndo: true);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task UndoAsync(Snapshot snapshot)
    {
        IsBusy = true;
        BusyText = L["busy.undoing"];
        try
        {
            var result = await Task.Run(() => _engine.Undo(snapshot, _catalog));
            ShowResult(result, L["result.undone"], "");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task UndoAllAsync()
    {
        if (!_dialogs.Confirm(L["history.undoAllConfirm"])) return;
        IsBusy = true;
        BusyText = L["busy.undoing"];
        try
        {
            var result = await Task.Run(() => _engine.UndoEverything(_catalog));
            ShowResult(result, L["result.undone"], "");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void ShowResult(ApplyResult result, string successText, string extra, bool offerUndo = false)
    {
        RefreshStates();
        LoadHistory();

        if (!result.Success)
        {
            SetBanner(BannerKind.Error, result.RolledBack
                ? L.Format("result.rolledBack", result.Error ?? "")
                : L.Format("result.failed", result.Error ?? ""));
            return;
        }

        var notes = new List<string>();
        if (extra.Length > 0) notes.Add(extra);
        if (result.Restart == RestartRequirement.Explorer) notes.Add(L["result.needsExplorer"]);
        if (result.Restart >= RestartRequirement.SignOut) notes.Add(L["result.needsSignOut"]);

        SetBanner(BannerKind.Success, successText, string.Join(" ", notes),
            undoable: offerUndo ? result.Snapshot : null,
            explorer: result.Restart == RestartRequirement.Explorer);
    }

    private async Task RestartExplorerAsync()
    {
        IsBusy = true;
        try { await ExplorerService.RestartAsync(); }
        finally { IsBusy = false; }
        BannerShowsExplorer = false;
    }

    /// <summary>Reads every tweak's state again from the registry and drops pending edits.</summary>
    private void RefreshStates()
    {
        foreach (var t in Tweaks)
        {
            t.State = _engine.GetState(t.Tweak);
            t.ResetToActual();
        }
        RaisePending();
        UpdateCounts();
        RefreshView();
    }

    private void LoadHistory()
    {
        History.Clear();
        foreach (var s in _engine.Store.LoadAll().Reverse())
            History.Add(new SnapshotItemViewModel(s, _byId));
        Raise(nameof(HasHistory));
        CommandManager.InvalidateRequerySuggested();
    }

    public bool HasHistory => History.Count > 0;

    // ---------- Updates ----------

    public ICommand InstallUpdateCommand { get; }
    public ICommand CheckUpdatesCommand { get; }
    public ICommand OpenReleaseNotesCommand { get; }

    private UpdateInfo? _update;
    private bool _checkingUpdates;
    public bool HasUpdate => _update is not null;
    public string UpdateText => _update is null ? "" : L.Format("update.available", _update.Version.ToString(3));

    public bool CheckForUpdates
    {
        get => _settings.CheckForUpdates;
        set
        {
            if (_settings.CheckForUpdates == value) return;
            _settings.CheckForUpdates = value;
            _settings.Save();
            Raise();
        }
    }

    private async Task CheckUpdatesAsync(bool silent)
    {
        _checkingUpdates = true;
        CommandManager.InvalidateRequerySuggested();
        try
        {
            var result = await UpdateService.CheckAsync();
            _update = result.Update;
            Raise(nameof(HasUpdate));
            Raise(nameof(UpdateText));
            if (silent) return;
            if (!result.Succeeded) SetBanner(BannerKind.Error, L["update.checkFailed"]);
            else if (_update is null) SetBanner(BannerKind.Info, L.Format("update.upToDate", Version));
        }
        finally
        {
            _checkingUpdates = false;
            CommandManager.InvalidateRequerySuggested();
        }
    }

    private async Task InstallUpdateAsync()
    {
        if (_update is null) return;
        if (PendingCount > 0 && !_dialogs.Confirm(L.Format("close.pending", PendingCount))) return;
        IsBusy = true;
        BusyText = L["update.downloading"];
        try
        {
            await UpdateService.InstallAsync(_update);
            IsExiting = true;
            System.Windows.Application.Current.Shutdown();
        }
        catch (Exception ex) when (ex is System.Net.Http.HttpRequestException
                                       or IOException or UnauthorizedAccessException or InvalidOperationException
                                       or TaskCanceledException)
        {
            SetBanner(BannerKind.Error, L.Format("update.failed", ex.Message));
        }
        finally
        {
            IsBusy = false;
        }
    }

    // ---------- About page ----------

    public string BackupFolder => _engine.Store.Folder;
    public string WindowsBuildText => L.Format("about.windows", _engine.WindowsBuild);
    public string Version => typeof(MainViewModel).Assembly.GetName().Version?.ToString(3) ?? "";

    /// <summary>Set when the app closes itself (after an update), so no "are you sure" is asked.</summary>
    public bool IsExiting { get; private set; }

    public bool ConfirmClose() => PendingCount == 0 || _dialogs.Confirm(L.Format("close.pending", PendingCount));
}
