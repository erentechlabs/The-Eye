using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using TheEye.Models;
using TheEye.Native;

namespace TheEye.Services;

public sealed class SettingsService
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public SettingsService()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        StorageDirectory = Path.Combine(appData, "TheEye");
        SettingsPath = Path.Combine(StorageDirectory, "settings.json");
    }

    public string StorageDirectory { get; }
    public string SettingsPath { get; }

    public async Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (!File.Exists(SettingsPath))
            {
                return new AppSettings();
            }

            await using var stream = File.OpenRead(SettingsPath);
            var settings = await JsonSerializer.DeserializeAsync<AppSettings>(stream, _jsonOptions, cancellationToken);
            return Normalize(settings ?? new AppSettings());
        }
        catch (JsonException)
        {
            throw new InvalidOperationException("The settings file could not be read. Save your settings again from the Settings window.");
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            Directory.CreateDirectory(StorageDirectory);
            var tempPath = SettingsPath + ".tmp";
            await using (var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                await JsonSerializer.SerializeAsync(stream, Normalize(settings), _jsonOptions, cancellationToken);
                await stream.FlushAsync(cancellationToken);
            }

            File.Move(tempPath, SettingsPath, true);
        }
        finally
        {
            _gate.Release();
        }
    }

    public static string ProtectApiKey(string apiKey)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new ArgumentException("The API key cannot be empty.", nameof(apiKey));
        }

        var bytes = Encoding.UTF8.GetBytes(apiKey.Trim());
        var input = CreateBlob(bytes);
        try
        {
            if (!NativeMethods.CryptProtectData(
                    ref input,
                    "TheEye OpenAI API key",
                    IntPtr.Zero,
                    IntPtr.Zero,
                    IntPtr.Zero,
                    NativeMethods.CryptProtectUiForbidden,
                    out var output))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "The API key could not be protected with Windows DPAPI.");
            }

            try
            {
                var encrypted = new byte[output.Size];
                Marshal.Copy(output.Data, encrypted, 0, output.Size);
                return Convert.ToBase64String(encrypted);
            }
            finally
            {
                if (output.Data != IntPtr.Zero) NativeMethods.LocalFree(output.Data);
            }
        }
        finally
        {
            ZeroAndFree(input, bytes.Length);
            Array.Clear(bytes);
        }
    }

    public static string? UnprotectApiKey(string? protectedValue)
    {
        if (string.IsNullOrWhiteSpace(protectedValue))
        {
            return null;
        }

        byte[] encrypted;
        try
        {
            encrypted = Convert.FromBase64String(protectedValue);
        }
        catch (FormatException)
        {
            throw new InvalidOperationException("The saved API key is invalid. Enter it again in Settings.");
        }

        var input = CreateBlob(encrypted);
        try
        {
            if (!NativeMethods.CryptUnprotectData(
                    ref input,
                    IntPtr.Zero,
                    IntPtr.Zero,
                    IntPtr.Zero,
                    IntPtr.Zero,
                    NativeMethods.CryptProtectUiForbidden,
                    out var output))
            {
                throw new InvalidOperationException("The saved API key could not be opened with this Windows account. Enter it again in Settings.");
            }

            try
            {
                var clear = new byte[output.Size];
                Marshal.Copy(output.Data, clear, 0, output.Size);
                try
                {
                    return Encoding.UTF8.GetString(clear);
                }
                finally
                {
                    Array.Clear(clear);
                }
            }
            finally
            {
                if (output.Data != IntPtr.Zero) NativeMethods.LocalFree(output.Data);
            }
        }
        finally
        {
            ZeroAndFree(input, encrypted.Length);
            Array.Clear(encrypted);
        }
    }

    private static AppSettings Normalize(AppSettings settings)
    {
        settings.Model = string.IsNullOrWhiteSpace(settings.Model)
            ? settings.Provider == AiProvider.Ollama
                ? Core.AppConstants.DefaultOllamaModel
                : Core.AppConstants.DefaultOpenAiModel
            : settings.Model.Trim();

        // Safely migrate settings from the OpenAI-only MVP to the free local provider.
        if (settings.Provider == AiProvider.Ollama && settings.Model.StartsWith("gpt-", StringComparison.OrdinalIgnoreCase))
        {
            settings.Model = Core.AppConstants.DefaultOllamaModel;
        }
        else if (settings.Provider == AiProvider.OpenAi &&
                 (settings.Model.StartsWith("qwen", StringComparison.OrdinalIgnoreCase) ||
                  settings.Model.StartsWith("gemma", StringComparison.OrdinalIgnoreCase)))
        {
            settings.Model = Core.AppConstants.DefaultOpenAiModel;
        }

        settings.Hotkey = string.IsNullOrWhiteSpace(settings.Hotkey) ? Core.AppConstants.DefaultHotkey : settings.Hotkey.Trim();
        return settings;
    }

    private static NativeMethods.DataBlob CreateBlob(byte[] bytes)
    {
        var pointer = Marshal.AllocHGlobal(bytes.Length);
        Marshal.Copy(bytes, 0, pointer, bytes.Length);
        return new NativeMethods.DataBlob { Size = bytes.Length, Data = pointer };
    }

    private static void ZeroAndFree(NativeMethods.DataBlob blob, int length)
    {
        if (blob.Data == IntPtr.Zero) return;
        for (var i = 0; i < length; i++) Marshal.WriteByte(blob.Data, i, 0);
        Marshal.FreeHGlobal(blob.Data);
    }
}
