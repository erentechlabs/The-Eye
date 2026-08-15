using TheEye.Models;

namespace TheEye.Services;

public interface IAnalysisService : IDisposable
{
    Task<string> AnalyzeAsync(
        AnalysisRequest request,
        AppSettings settings,
        string? apiKey,
        CancellationToken cancellationToken);
}
