namespace TheEye.Core;

public static class AppConstants
{
    public const string AppName = "TheEye";

    public const string SystemPrompt =
        "Analyze the screenshot and the extracted text. Infer what the user is trying to do in this window. Identify any question, problem, error message, or relevant content and provide a directly useful answer. Avoid unnecessary explanation. If the screen contains a question, answer it. If it shows an error, suggest a solution. If it contains text, summarize it or explain the required action. Respond in English using plain text only; do not use Markdown, asterisks, or heading markers.";

    public const string DefaultOllamaModel = "qwen3-vl:8b";
    public const string DefaultOpenAiModel = "gpt-5.6-terra";
    public const string DefaultHotkey = "Right";
    public const int MaximumExtractedTextLength = 30_000;
    public const int MaximumHistoryEntries = 100;
}
