using System.Windows;
using System.Windows.Threading;
using TweakSafe.App.Views;
using TweakSafe.Core.Localization;

namespace TweakSafe.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnUnhandled;
        var window = new MainWindow();
        MainWindow = window;
        window.Show();
    }

    private static void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        // Every registry write is already protected by a snapshot and rollback inside the engine;
        // this only keeps the window alive and tells the user what happened.
        MessageBox.Show(Loc.Instance.Format("error.unexpected", e.Exception.Message), "MFR TweakSafe",
            MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }
}
