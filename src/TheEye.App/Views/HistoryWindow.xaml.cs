using System.Windows;
using TheEye.Models;

namespace TheEye.Views;

public partial class HistoryWindow : Window
{
    public HistoryWindow()
    {
        InitializeComponent();
    }

    public event EventHandler? ClearRequested;

    public void ShowEntries(IReadOnlyList<HistoryEntry> entries)
    {
        HistoryList.ItemsSource = entries;
        EmptyText.Visibility = entries.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void CopyButton_Click(object sender, RoutedEventArgs e)
    {
        if (HistoryList.SelectedItem is not HistoryEntry entry) return;
        try
        {
            Clipboard.SetText(entry.Answer);
        }
        catch (Exception)
        {
            MessageBox.Show(this, "The clipboard is currently unavailable.", "TheEye", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ClearButton_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(
                this,
                "Permanently delete the local response history?",
                "TheEye",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question) == MessageBoxResult.Yes)
        {
            ClearRequested?.Invoke(this, EventArgs.Empty);
        }
    }
}
