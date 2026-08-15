using System.Windows;
using TheEye.Models;
using TheEye.Services;
using TheEye.Views;

namespace TheEye;

public sealed class AppController : IDisposable
{
    private readonly SettingsService _settingsService = new();
    private readonly HistoryService _historyService;
    private readonly WindowSelectionService _selectionService = new();
    private readonly WindowCaptureService _captureService = new();
    private readonly AccessibilityTextService _textService = new();
    private readonly OpenAiAnalysisService _openAiAnalysisService = new();
    private readonly OllamaAnalysisService _ollamaAnalysisService = new();
    private readonly TrayIconService _trayIcon = new();
    private readonly SelectionBorderWindow _selectionBorder = new();
    private readonly WindowPickerOverlay _selectionOverlay = new();
    private readonly AssistantPanelWindow _assistantPanel = new();
    private SettingsWindow? _settingsWindow;
    private HistoryWindow? _historyWindow;
    private WindowInfo? _selectedWindow;
    private CancellationTokenSource? _analysisCancellation;
    private bool _isAnalyzing;
    private bool _disposed;

    public AppController()
    {
        _historyService = new HistoryService(_settingsService);

        _trayIcon.OpenRequested += async (_, _) => await RestoreOrStartSelectionAsync();
        _trayIcon.SelectWindowRequested += async (_, _) => await StartSelectionAsync();
        _trayIcon.SettingsRequested += async (_, _) => await ShowSettingsAsync();
        _trayIcon.HistoryRequested += async (_, _) => await ShowHistoryAsync();
        _trayIcon.ExitRequested += (_, _) => Exit();

        _selectionService.WindowSelected += SelectionService_WindowSelected;
        _selectionService.SelectionFailed += (_, message) =>
        {
            _trayIcon.ShowError(message);
            _selectionOverlay.ShowPicker();
        };
        _selectionService.AnalyzeRequested += async (_, _) => await AnalyzeSelectedWindowAsync();
        _selectionService.CancelRequested += (_, _) => HideToTray();

        _assistantPanel.AskAgainRequested += async (_, _) => await AnalyzeSelectedWindowAsync();
        _assistantPanel.CloseRequested += (_, _) => HideToTray();
        _selectionOverlay.PointSelected += (x, y) => _selectionService.SelectWindowAt(x, y);
        _selectionOverlay.CancelRequested += (_, _) => HideToTray();
    }

    public async Task InitializeAsync()
    {
        var settings = await _settingsService.LoadAsync();
        await _settingsService.SaveAsync(settings);
        if (settings.Provider == AiProvider.OpenAi && string.IsNullOrWhiteSpace(settings.EncryptedApiKey))
        {
            await ShowSettingsAsync();
        }
        else
        {
            var provider = settings.Provider == AiProvider.Ollama ? "Local Qwen model" : "OpenAI";
            _trayIcon.ShowInfo("TheEye is ready", $"{provider} is active. Click the tray icon to select a window.");
        }
    }

    public Task ActivateAsync() => RestoreOrStartSelectionAsync();

    public Task StartNewSelectionAsync() => StartSelectionAsync();

    public Task OpenSettingsAsync() => ShowSettingsAsync();

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _analysisCancellation?.Cancel();
        _analysisCancellation?.Dispose();
        _selectionService.Dispose();
        _trayIcon.Dispose();
        _openAiAnalysisService.Dispose();
        _ollamaAnalysisService.Dispose();
        _selectionBorder.Close();
        _selectionOverlay.Close();
        _assistantPanel.Close();
        _settingsWindow?.Close();
        _historyWindow?.Close();
    }

    private async Task StartSelectionAsync()
    {
        try
        {
            var settings = await _settingsService.LoadAsync();
            if (settings.Provider == AiProvider.OpenAi && string.IsNullOrWhiteSpace(settings.EncryptedApiKey))
            {
                _trayIcon.ShowError("Save an OpenAI API key before starting an analysis.");
                await ShowSettingsAsync();
                return;
            }

            _analysisCancellation?.Cancel();
            _assistantPanel.Hide();
            _selectionBorder.HideBorder();
            _selectionService.StartWindowSelection(settings.Hotkey);
            _selectionOverlay.ShowPicker();
            _trayIcon.ShowInfo("Window selection", "Click the window to analyze. Press Esc to cancel.");
        }
        catch (Exception exception)
        {
            _trayIcon.ShowError(exception.Message);
        }
    }

    private async Task RestoreOrStartSelectionAsync()
    {
        if (_selectedWindow is null || !Native.NativeMethods.IsWindow(_selectedWindow.Handle))
        {
            _selectedWindow = null;
            await StartSelectionAsync();
            return;
        }

        try
        {
            if (_assistantPanel.IsVisible)
            {
                _assistantPanel.Activate();
                return;
            }

            var settings = await _settingsService.LoadAsync();
            _selectionService.StartAnalysisSession(settings.Hotkey);
            _selectionOverlay.HidePicker();

            if (Native.NativeMethods.IsIconic(_selectedWindow.Handle))
            {
                _selectionBorder.HideBorder();
            }
            else
            {
                var physicalBounds = Native.WindowGeometry.GetPhysicalBounds(_selectedWindow.Handle);
                _selectedWindow = _selectedWindow with
                {
                    Bounds = Native.WindowGeometry.PhysicalToDip(_selectedWindow.Handle, physicalBounds)
                };
                _selectionBorder.ShowFor(_selectedWindow);
                _assistantPanel.PositionNextTo(_selectedWindow);
            }

            _assistantPanel.Show();
            _assistantPanel.Activate();
        }
        catch (Exception exception)
        {
            _trayIcon.ShowError($"The selected window could not be restored: {exception.Message}");
        }
    }

    private void SelectionService_WindowSelected(object? sender, WindowInfo window)
    {
        _selectionOverlay.HidePicker();
        _selectedWindow = window;
        _selectionBorder.ShowFor(window);
        _assistantPanel.PrepareFor(window);
        _assistantPanel.Show();
        _assistantPanel.Activate();
        _trayIcon.ShowInfo("Window selected", $"Press the configured shortcut to analyze. Window: {window.Title}");
    }

    private async Task AnalyzeSelectedWindowAsync()
    {
        if (_isAnalyzing || _selectedWindow is null) return;
        var selected = _selectedWindow;
        if (!Native.NativeMethods.IsWindow(selected.Handle))
        {
            _selectedWindow = null;
            _assistantPanel.ShowError("The selected window is no longer open. Select another window.");
            return;
        }

        _isAnalyzing = true;
        _analysisCancellation?.Dispose();
        _analysisCancellation = new CancellationTokenSource();
        var cancellationToken = _analysisCancellation.Token;
        byte[]? imageBytes = null;

        try
        {
            var currentPhysicalBounds = Native.WindowGeometry.GetPhysicalBounds(selected.Handle);
            selected = selected with
            {
                Bounds = Native.WindowGeometry.PhysicalToDip(selected.Handle, currentPhysicalBounds)
            };
            _selectedWindow = selected;

            var settings = await _settingsService.LoadAsync(cancellationToken);
            var apiKey = settings.Provider == AiProvider.OpenAi
                ? SettingsService.UnprotectApiKey(settings.EncryptedApiKey)
                : null;
            if (settings.Provider == AiProvider.OpenAi && string.IsNullOrWhiteSpace(apiKey))
            {
                throw new InvalidOperationException("No OpenAI API key was found. Save a key in Settings.");
            }

            _assistantPanel.ShowLoading(selected);
            var question = _assistantPanel.CustomQuestion;
            var textTask = _textService.ExtractTextAsync(selected.Handle, cancellationToken);

            if (settings.AnalysisMode == AnalysisMode.ImageAndText)
            {
                // Briefly hide TheEye windows so they do not appear if screen-copy capture is used as a fallback.
                _assistantPanel.Hide();
                _selectionBorder.HideBorder();
                await Task.Delay(80, cancellationToken);
                imageBytes = await Task.Run(() => _captureService.CapturePng(selected.Handle), cancellationToken);
                _selectionBorder.ShowFor(selected);
                _assistantPanel.ShowLoading(selected);
            }

            var extractedText = await textTask;
            if (settings.AnalysisMode == AnalysisMode.TextOnly && string.IsNullOrWhiteSpace(extractedText))
            {
                throw new InvalidOperationException(
                    "This window did not expose readable text through the accessibility API. Enable image and text analysis in Settings and try again.");
            }

            var request = new AnalysisRequest(selected.Title, extractedText, question, imageBytes);
            var service = settings.Provider == AiProvider.Ollama
                ? (IAnalysisService)_ollamaAnalysisService
                : _openAiAnalysisService;
            var answer = PlainTextFormatter.FromMarkdown(
                await service.AnalyzeAsync(request, settings, apiKey, cancellationToken));
            cancellationToken.ThrowIfCancellationRequested();
            _assistantPanel.ShowAnswer(answer);

            if (settings.KeepHistory)
            {
                await _historyService.AddAsync(
                    new HistoryEntry(Guid.NewGuid(), DateTimeOffset.Now, selected.Title, question, answer),
                    cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            // Closing with Esc is intentional and does not require another error message.
        }
        catch (Exception exception)
        {
            if (_selectionService.IsActive && Native.NativeMethods.IsWindow(selected.Handle))
            {
                _selectionBorder.ShowFor(selected);
            }
            _assistantPanel.ShowError(exception.Message);
        }
        finally
        {
            if (imageBytes is not null) Array.Clear(imageBytes);
            _isAnalyzing = false;
        }
    }

    private async Task ShowSettingsAsync()
    {
        try
        {
            if (_settingsWindow is not null)
            {
                _settingsWindow.Activate();
                return;
            }

            var settings = await _settingsService.LoadAsync();
            var window = new SettingsWindow();
            _settingsWindow = window;
            window.LoadSettings(settings, !string.IsNullOrWhiteSpace(settings.EncryptedApiKey));
            window.SaveRequested += SaveSettingsAsync;
            window.Closed += (_, _) => _settingsWindow = null;
            window.Show();
            window.Activate();
        }
        catch (Exception exception)
        {
            _trayIcon.ShowError(exception.Message);
        }
    }

    private async void SaveSettingsAsync(SettingsSaveRequest request)
    {
        if (_settingsWindow is null) return;
        try
        {
            var current = await _settingsService.LoadAsync();
            current.Provider = request.Provider;
            current.Model = request.Model;
            current.Hotkey = request.Hotkey;
            current.AnalysisMode = request.AnalysisMode;
            current.KeepHistory = request.KeepHistory;

            if (request.RemoveApiKey)
            {
                current.EncryptedApiKey = null;
            }
            else if (!string.IsNullOrWhiteSpace(request.NewApiKey))
            {
                current.EncryptedApiKey = SettingsService.ProtectApiKey(request.NewApiKey);
            }

            await _settingsService.SaveAsync(current);
            if (!request.KeepHistory) await _historyService.ClearAsync();
            if (_selectionService.IsActive) _selectionService.UpdateHotkey(current.Hotkey);
            _settingsWindow?.SaveSucceeded();
            _trayIcon.ShowInfo("Settings saved", "Changes take effect immediately.");
        }
        catch (Exception exception)
        {
            _settingsWindow?.ShowSaveError(exception.Message);
        }
    }

    private async Task ShowHistoryAsync()
    {
        try
        {
            var settings = await _settingsService.LoadAsync();
            if (!settings.KeepHistory)
            {
                _trayIcon.ShowInfo("Local history is off", "You can enable history in Settings.");
                return;
            }

            var entries = await _historyService.LoadAsync();
            if (_historyWindow is not null)
            {
                _historyWindow.ShowEntries(entries);
                _historyWindow.Activate();
                return;
            }

            var window = new HistoryWindow();
            _historyWindow = window;
            window.ShowEntries(entries);
            window.ClearRequested += async (_, _) =>
            {
                await _historyService.ClearAsync();
                window.ShowEntries(Array.Empty<HistoryEntry>());
            };
            window.Closed += (_, _) => _historyWindow = null;
            window.Show();
        }
        catch (Exception exception)
        {
            _trayIcon.ShowError(exception.Message);
        }
    }

    private void HideToTray()
    {
        _analysisCancellation?.Cancel();
        _selectionService.Stop();
        _selectionBorder.HideBorder();
        _selectionOverlay.HidePicker();
        _assistantPanel.Hide();
    }

    private void Exit()
    {
        HideToTray();
        _selectedWindow = null;
        Dispose();
        System.Windows.Application.Current.Shutdown();
    }

}
