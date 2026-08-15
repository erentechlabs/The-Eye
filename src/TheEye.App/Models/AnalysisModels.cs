namespace TheEye.Models;

public sealed record AnalysisRequest(
    string WindowTitle,
    string ExtractedText,
    string? CustomQuestion,
    byte[]? PngImage);

public sealed record HistoryEntry(
    Guid Id,
    DateTimeOffset CreatedAt,
    string WindowTitle,
    string? Question,
    string Answer);
