using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using TheEye.Core;
using TheEye.Models;

namespace TheEye.Services;

public sealed class OllamaAnalysisService : IAnalysisService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly HttpClient _httpClient = new()
    {
        BaseAddress = new Uri("http://localhost:11434/"),
        Timeout = TimeSpan.FromMinutes(4)
    };

    public async Task<string> AnalyzeAsync(
        AnalysisRequest request,
        AppSettings settings,
        string? apiKey,
        CancellationToken cancellationToken)
    {
        var userMessage = BuildUserMessage(request);
        var userContent = request.PngImage is null
            ? new OllamaMessage("user", userMessage, null)
            : new OllamaMessage("user", userMessage, [Convert.ToBase64String(request.PngImage)]);

        var payload = new
        {
            model = settings.Model,
            stream = false,
            messages = new object[]
            {
                new OllamaMessage("system", AppConstants.SystemPrompt, null),
                userContent
            },
            options = new
            {
                temperature = 0.2,
                num_ctx = 16_384
            }
        };

        using var message = new HttpRequestMessage(HttpMethod.Post, "api/chat")
        {
            Content = new StringContent(JsonSerializer.Serialize(payload, JsonOptions), Encoding.UTF8, "application/json")
        };

        HttpResponseMessage response;
        try
        {
            response = await _httpClient.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new InvalidOperationException("The local model took too long to respond. Try again.", exception);
        }
        catch (HttpRequestException exception)
        {
            throw new InvalidOperationException(
                "Could not connect to Ollama. Make sure Ollama is running, or open it from the Start menu.",
                exception);
        }

        using (response)
        {
            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                throw new InvalidOperationException(ReadError(json) ??
                    $"The Ollama request failed (HTTP {(int)response.StatusCode}).");
            }

            try
            {
                using var document = JsonDocument.Parse(json);
                if (document.RootElement.TryGetProperty("message", out var responseMessage) &&
                    responseMessage.TryGetProperty("content", out var content) &&
                    content.ValueKind == JsonValueKind.String &&
                    !string.IsNullOrWhiteSpace(content.GetString()))
                {
                    return content.GetString()!.Trim();
                }
            }
            catch (JsonException exception)
            {
                throw new InvalidOperationException("Ollama returned an unreadable response.", exception);
            }

            throw new InvalidOperationException("The local model responded but did not produce readable text.");
        }
    }

    public async Task<bool> IsReadyAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await _httpClient.GetAsync("api/version", cancellationToken);
            return response.IsSuccessStatusCode;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            return false;
        }
    }

    public void Dispose() => _httpClient.Dispose();

    private static string BuildUserMessage(AnalysisRequest request)
    {
        var builder = new StringBuilder();
        builder.AppendLine($"Selected window: {request.WindowTitle}");
        if (!string.IsNullOrWhiteSpace(request.CustomQuestion))
        {
            builder.AppendLine($"User's custom question: {request.CustomQuestion.Trim()}");
        }

        builder.AppendLine("Text extracted through the accessibility API:");
        builder.AppendLine(string.IsNullOrWhiteSpace(request.ExtractedText)
            ? "[No readable text could be extracted.]"
            : request.ExtractedText);
        return builder.ToString();
    }

    private static string? ReadError(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            if (!document.RootElement.TryGetProperty("error", out var error)) return null;
            var message = error.GetString();
            if (string.IsNullOrWhiteSpace(message)) return null;
            if (message.Contains("not found", StringComparison.OrdinalIgnoreCase))
            {
                return "The selected Ollama model is not installed. Check the model name in Settings.";
            }

            return $"Ollama error: {message}";
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed record OllamaMessage(string Role, string Content, string[]? Images);
}
