using System.Windows;
using TweakSafe.App.ViewModels;
using TweakSafe.Core.Localization;

namespace TweakSafe.App.Views;

/// <summary>
/// The "simulate" step: lists every registry value that will change, current and new,
/// grouped by tweak. Nothing is written until the user clicks Apply.
/// </summary>
public partial class ReviewWindow : Window
{
    public sealed record Group(string Title, bool IsModerate, IReadOnlyList<ReviewRow> Rows);

    public ReviewWindow(IReadOnlyList<ReviewRow> rows, int tweakCount, bool createRestorePoint)
    {
        InitializeComponent();
        Groups.ItemsSource = rows
            .GroupBy(r => r.TweakTitle)
            .Select(g => new Group(g.Key, g.First().IsModerate, g.ToList()))
            .ToList();
        RestorePointBox.IsChecked = createRestorePoint;
        ApplyButton.Content = Loc.Instance["review.apply"];
        Summary.Text = Loc.Instance.Format("review.summary", tweakCount, rows.Count);
        Loaded += (_, _) => ApplyButton.Focus();
    }

    public bool CreateRestorePoint => RestorePointBox.IsChecked == true;

    private void OnApply(object sender, RoutedEventArgs e) => DialogResult = true;
}
