using System.ComponentModel;
using System.Windows;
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

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_vm.IsExiting && (_vm.IsBusy || !_vm.ConfirmClose()))
            e.Cancel = true;
        base.OnClosing(e);
    }

    public ReviewDecision? Review(IReadOnlyList<ReviewRow> rows, bool createRestorePointDefault)
    {
        var dialog = new ReviewWindow(rows, createRestorePointDefault) { Owner = this };
        return dialog.ShowDialog() == true ? new ReviewDecision(dialog.CreateRestorePoint) : null;
    }

    public bool Confirm(string message) =>
        MessageBox.Show(this, message, "MF TweakSafe", MessageBoxButton.YesNo, MessageBoxImage.Question,
            MessageBoxResult.No) == MessageBoxResult.Yes;
}
