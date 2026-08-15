using TheEye.Core;

namespace TheEye.Models;

public enum AnalysisMode
{
    TextOnly,
    ImageAndText
}

public enum AiProvider
{
    Ollama,
    OpenAi
}

public sealed class AppSettings
{
    public AiProvider Provider { get; set; } = AiProvider.Ollama;
    public string Model { get; set; } = AppConstants.DefaultOllamaModel;
    public string Hotkey { get; set; } = AppConstants.DefaultHotkey;
    public AnalysisMode AnalysisMode { get; set; } = AnalysisMode.ImageAndText;
    public bool KeepHistory { get; set; }
    public string? EncryptedApiKey { get; set; }

    public AppSettings Clone() => new()
    {
        Provider = Provider,
        Model = Model,
        Hotkey = Hotkey,
        AnalysisMode = AnalysisMode,
        KeepHistory = KeepHistory,
        EncryptedApiKey = EncryptedApiKey
    };
}

public sealed record SettingsSaveRequest(
    AiProvider Provider,
    string Model,
    string Hotkey,
    AnalysisMode AnalysisMode,
    bool KeepHistory,
    string? NewApiKey,
    bool RemoveApiKey);
