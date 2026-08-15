using System.Windows;
using System.Windows.Input;
using TheEye.Models;
using TheEye.Native;

namespace TheEye.Views;

public partial class AssistantPanelWindow : Window
{
    public AssistantPanelWindow()
    {
        InitializeComponent();
        QuestionTextBox.TextChanged += (_, _) =>
            QuestionPlaceholder.Visibility = string.IsNullOrEmpty(QuestionTextBox.Text)
                ? Visibility.Visible
                : Visibility.Collapsed;
    }

    public event EventHandler? AskAgainRequested;
    public event EventHandler? CloseRequested;

    public string? CustomQuestion => string.IsNullOrWhiteSpace(QuestionTextBox.Text)
        ? null
        : QuestionTextBox.Text.Trim();

    public void PrepareFor(WindowInfo window)
    {
        WindowTitleText.Text = window.Title;
        QuestionTextBox.Clear();
        AnswerText.Text = "Ready. Press the configured shortcut to analyze.";
        StatusText.Visibility = Visibility.Collapsed;
        SetBusy(false);
        PositionNextTo(window);
    }

    public void ShowLoading(WindowInfo window)
    {
        WindowTitleText.Text = window.Title;
        StatusText.Visibility = Visibility.Collapsed;
        AnswerText.Text = "";
        SetBusy(true);
        PositionNextTo(window);
        if (!IsVisible) Show();
    }

    public void ShowAnswer(string answer)
    {
        AnswerText.Text = answer;
        SetBusy(false);
        StatusText.Visibility = Visibility.Collapsed;
        AnswerScroller.ScrollToTop();
        if (!IsVisible) Show();
    }

    public void ShowError(string message)
    {
        SetBusy(false);
        AnswerText.Text = "";
        StatusText.Text = message;
        StatusText.Foreground = (System.Windows.Media.Brush)FindResource("ErrorBrush");
        StatusText.Visibility = Visibility.Visible;
        if (!IsVisible) Show();
    }

    public void PositionNextTo(WindowInfo window)
    {
        var work = WindowGeometry.GetWorkAreaDip(window.Handle);
        const double margin = 14;
        var panelWidth = Width;
        var panelHeight = Height;

        if (work.Right - window.Bounds.Right >= panelWidth + margin)
        {
            Left = window.Bounds.Right + margin;
        }
        else if (window.Bounds.Left - work.Left >= panelWidth + margin)
        {
            Left = window.Bounds.Left - panelWidth - margin;
        }
        else
        {
            Left = work.Right - panelWidth - margin;
        }

        Top = Math.Clamp(window.Bounds.Top, work.Top + margin, Math.Max(work.Top + margin, work.Bottom - panelHeight - margin));
    }

    private void SetBusy(bool busy)
    {
        LoadingPanel.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        AnswerScroller.Visibility = busy ? Visibility.Collapsed : Visibility.Visible;
        AskAgainButton.IsEnabled = !busy;
        CopyButton.IsEnabled = !busy && !string.IsNullOrWhiteSpace(AnswerText.Text);
        QuestionTextBox.IsEnabled = !busy;
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed) DragMove();
    }

    private void CopyButton_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(AnswerText.Text)) return;
        try
        {
            Clipboard.SetText(AnswerText.Text);
            StatusText.Text = "Response copied to the clipboard.";
            StatusText.Foreground = (System.Windows.Media.Brush)FindResource("MutedTextBrush");
            StatusText.Visibility = Visibility.Visible;
        }
        catch (Exception)
        {
            StatusText.Text = "The clipboard is currently unavailable. Try again in a few seconds.";
            StatusText.Visibility = Visibility.Visible;
        }
    }

    private void AskAgainButton_Click(object sender, RoutedEventArgs e) => AskAgainRequested?.Invoke(this, EventArgs.Empty);

    private void CloseButton_Click(object sender, RoutedEventArgs e) => CloseRequested?.Invoke(this, EventArgs.Empty);
}
