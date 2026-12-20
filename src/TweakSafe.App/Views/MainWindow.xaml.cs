using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TweakSafe.App.ViewModels;

namespace TweakSafe.App.Views;

public partial class MainWindow : Window, IDialogs
{
    private readonly MainViewModel _vm;

    public MainWindow()
    {
        InitializeComponent();
        _vm = new MainViewModel(this);
        DataContext = _vm;

        // Ctrl+F jumps to the search box.
        CommandBindings.Add(new CommandBinding(ApplicationCommands.Find, (_, _) =>
        {
            if (!_vm.IsTweaksPage) _vm.SelectedNav = _vm.NavItems[0];
            SearchBox.Focus();
            SearchBox.SelectAll();
        }));
        InputBindings.Add(new KeyBinding(ApplicationCommands.Find, Key.F, ModifierKeys.Control));
    }

    /// <summary>Fits the window on small screens (the default size is larger than 1366×768 minus the taskbar).</summary>
    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var area = SystemParameters.WorkArea;
        Width = Math.Min(Width, area.Width - 32);
        Height = Math.Min(Height, area.Height - 32);
        MinWidth = Math.Min(MinWidth, Width);
        MinHeight = Math.Min(MinHeight, Height);
        Left = area.Left + (area.Width - Width) / 2;
        Top = area.Top + (area.Height - Height) / 2;
    }

    /// <summary>The menu is two lists (categories, and history/about); only one item may look selected.</summary>
    private void OnNavSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (e.AddedItems.Count == 0) return;
        var other = ReferenceEquals(sender, MainNav) ? FooterNav : MainNav;
        other.SelectedItem = null;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_vm.IsExiting && (_vm.IsBusy || !_vm.ConfirmClose()))
            e.Cancel = true;
        base.OnClosing(e);
    }

    public ReviewDecision? Review(IReadOnlyList<ReviewRow> rows, int tweakCount, bool createRestorePointDefault)
    {
        var dialog = new ReviewWindow(rows, tweakCount, createRestorePointDefault) { Owner = this };
        return dialog.ShowDialog() == true ? new ReviewDecision(dialog.CreateRestorePoint) : null;
    }

    public bool Confirm(string message) =>
        MessageBox.Show(this, message, "MF TweakSafe", MessageBoxButton.YesNo, MessageBoxImage.Question,
            MessageBoxResult.No) == MessageBoxResult.Yes;
}
