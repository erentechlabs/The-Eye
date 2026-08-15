using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using TheEye.Core;
using TheEye.Models;

namespace TheEye.Services;

public sealed class OpenAiAnalysisService : IAnalysisService
{
    private readonly HttpClient _httpClient = new()
    {
        BaseAddress = new Uri("https://api.openai.com/"),
        Timeout = TimeSpan.FromSeconds(90)
    };

    public async Task<string> AnalyzeAsync(
        AnalysisRequest request,
        AppSettings settings,
        string? apiKey,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException("No OpenAI API key was found. Save a key in Settings.");
        }

        using var message = new HttpRequestMessage(HttpMethod.Post, "v1/responses");
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        var contentParts = new List<object>
        {
            new { type = "input_text", text = BuildUserMessage(request) }
        };

        if (request.PngImage is not null)
        {
            contentParts.Add(new
            {
                type = "input_image",
                image_url = "data:image/png;base64," + Convert.ToBase64String(request.PngImage),
                detail = "auto"
            });
        }

        var payload = new
        {
            model = settings.Model,
            store = false,
            reasoning = new { effort = "low" },
            text = new { verbosity = "low" },
            max_output_tokens = 900,
            input = new object[]
            {
                new { role = "system", content = AppConstants.SystemPrompt },
                new { role = "user", content = contentParts }
            }
        };

        message.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

        HttpResponseMessage response;
        try
        {
            response = await _httpClient.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new InvalidOperationException("The AI request timed out. Check your internet connection and try again.", exception);
        }
        catch (HttpRequestException exception)
        {
            throw new InvalidOperationException("Could not connect to OpenAI. Check your internet connection.", exception);
        }

        using (response)
        {
            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                throw new InvalidOperationException(ToFriendlyApiError(response.StatusCode, json));
            }

            return ParseAnswer(json);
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

    private static string ParseAnswer(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.TryGetProperty("output_text", out var directText) &&
            directText.ValueKind == JsonValueKind.String &&
            !string.IsNullOrWhiteSpace(directText.GetString()))
        {
            return directText.GetString()!.Trim();
        }

        var parts = new List<string>();
        if (root.TryGetProperty("output", out var output) && output.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in output.EnumerateArray())
            {
                if (!item.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.Array) continue;
                foreach (var part in content.EnumerateArray())
                {
                    if (part.TryGetProperty("type", out var type) && type.GetString() == "output_text" &&
                        part.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String &&
                        !string.IsNullOrWhiteSpace(text.GetString()))
                    {
                        parts.Add(text.GetString()!);
                    }
                }
            }
        }

        if (parts.Count == 0)
        {
            throw new InvalidOperationException("OpenAI responded but did not return readable text. Try again.");
        }

        return string.Join(Environment.NewLine, parts).Trim();
    }

    private static string ToFriendlyApiError(HttpStatusCode statusCode, string json)
    {
        var apiMessage = TryReadApiMessage(json);
        return statusCode switch
        {
            HttpStatusCode.Unauthorized => "The API key is invalid or unauthorized. Check the key in Settings.",
            HttpStatusCode.TooManyRequests => "The OpenAI usage limit has been reached. Check your quota and billing settings, then try again later.",
            HttpStatusCode.BadRequest when !string.IsNullOrWhiteSpace(apiMessage) => $"OpenAI rejected the request: {apiMessage}",
            HttpStatusCode.Forbidden => "This API key cannot access the selected model. Check the model or project permissions.",
            >= HttpStatusCode.InternalServerError => "OpenAI is temporarily unavailable. Try again later.",
            _ when !string.IsNullOrWhiteSpace(apiMessage) => $"OpenAI error: {apiMessage}",
            _ => $"The OpenAI request failed (HTTP {(int)statusCode})."
        };
    }

    private static string? TryReadApiMessage(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.TryGetProperty("error", out var error) &&
                   error.TryGetProperty("message", out var message)
                ? message.GetString()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
