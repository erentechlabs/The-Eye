using System.Windows;
using TheEye.Core;
using TheEye.Models;
using TheEye.Native;

namespace TheEye.Views;

public partial class SettingsWindow : Window
{
    public SettingsWindow()
    {
        InitializeComponent();
    }

    public event Action<SettingsSaveRequest>? SaveRequested;

    public void LoadSettings(AppSettings settings, bool hasApiKey)
    {
        OllamaRadio.IsChecked = settings.Provider == AiProvider.Ollama;
        OpenAiRadio.IsChecked = settings.Provider == AiProvider.OpenAi;
        ModelTextBox.Text = settings.Model;
        HotkeyTextBox.Text = settings.Hotkey;
        ImageAndTextRadio.IsChecked = settings.AnalysisMode == AnalysisMode.ImageAndText;
        TextOnlyRadio.IsChecked = settings.AnalysisMode == AnalysisMode.TextOnly;
        KeepHistoryCheckBox.IsChecked = settings.KeepHistory;
        ApiKeyStatusText.Text = hasApiKey
            ? "An API key is securely saved for this Windows account with DPAPI. Enter a new key to replace it."
            : "No API key is currently saved.";
        RemoveApiKeyCheckBox.IsChecked = false;
        ApiKeyBox.Clear();
        ErrorText.Visibility = Visibility.Collapsed;
        SaveButton.IsEnabled = true;
        UpdateProviderUi(changeModel: false);
    }

    public void SaveSucceeded()
    {
        SaveButton.IsEnabled = true;
        Close();
    }

    public void ShowSaveError(string message)
    {
        SaveButton.IsEnabled = true;
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var gesture = HotkeyGesture.Parse(HotkeyTextBox.Text);
            if (string.IsNullOrWhiteSpace(ModelTextBox.Text))
            {
                throw new InvalidOperationException("Model name cannot be empty.");
            }

            if (ImageAndTextRadio.IsChecked != true && TextOnlyRadio.IsChecked != true)
            {
                throw new InvalidOperationException("Select an analysis mode.");
            }

            ErrorText.Visibility = Visibility.Collapsed;
            SaveButton.IsEnabled = false;
            SaveRequested?.Invoke(new SettingsSaveRequest(
                OllamaRadio.IsChecked == true ? AiProvider.Ollama : AiProvider.OpenAi,
                ModelTextBox.Text.Trim(),
                gesture.DisplayText,
                TextOnlyRadio.IsChecked == true ? AnalysisMode.TextOnly : AnalysisMode.ImageAndText,
                KeepHistoryCheckBox.IsChecked == true,
                string.IsNullOrWhiteSpace(ApiKeyBox.Password) ? null : ApiKeyBox.Password,
                RemoveApiKeyCheckBox.IsChecked == true));
            ApiKeyBox.Clear();
        }
        catch (Exception exception) when (exception is FormatException or InvalidOperationException)
        {
            ShowSaveError(exception.Message);
        }
    }

    private void ProviderRadio_Checked(object sender, RoutedEventArgs e) => UpdateProviderUi(changeModel: true);

    private void UpdateProviderUi(bool changeModel)
    {
        if (ApiKeySection is null || ProviderHelpText is null || ModelTextBox is null) return;

        var isOllama = OllamaRadio.IsChecked == true;
        ApiKeySection.Visibility = isOllama ? Visibility.Collapsed : Visibility.Visible;
        ProviderHelpText.Text = isOllama
            ? "Images stay on your computer; no API key or usage fee is required."
            : "Images are sent to the OpenAI API for analysis and may incur charges on your account.";

        if (!changeModel) return;
        if (isOllama && (string.IsNullOrWhiteSpace(ModelTextBox.Text) || ModelTextBox.Text.StartsWith("gpt-", StringComparison.OrdinalIgnoreCase)))
        {
            ModelTextBox.Text = AppConstants.DefaultOllamaModel;
        }
        else if (!isOllama &&
                 (string.IsNullOrWhiteSpace(ModelTextBox.Text) ||
                  ModelTextBox.Text.StartsWith("qwen", StringComparison.OrdinalIgnoreCase) ||
                  ModelTextBox.Text.StartsWith("gemma", StringComparison.OrdinalIgnoreCase)))
        {
            ModelTextBox.Text = AppConstants.DefaultOpenAiModel;
        }
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e) => Close();
}
