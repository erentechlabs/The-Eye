using System.Text.Json;
using TheEye.Core;
using TheEye.Models;

namespace TheEye.Services;

public sealed class HistoryService
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly string _path;
    private readonly JsonSerializerOptions _options = new() { WriteIndented = true };

    public HistoryService(SettingsService settingsService)
    {
        _path = Path.Combine(settingsService.StorageDirectory, "history.json");
    }

    public async Task<IReadOnlyList<HistoryEntry>> LoadAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (!File.Exists(_path)) return Array.Empty<HistoryEntry>();
            await using var stream = File.OpenRead(_path);
            var entries = await JsonSerializer.DeserializeAsync<List<HistoryEntry>>(stream, _options, cancellationToken);
            return (entries ?? []).OrderByDescending(entry => entry.CreatedAt).ToArray();
        }
        catch (JsonException)
        {
            return Array.Empty<HistoryEntry>();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task AddAsync(HistoryEntry entry, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var entries = await LoadWithoutLockAsync(cancellationToken);
            entries.Insert(0, entry);
            if (entries.Count > AppConstants.MaximumHistoryEntries)
            {
                entries.RemoveRange(AppConstants.MaximumHistoryEntries, entries.Count - AppConstants.MaximumHistoryEntries);
            }

            var directory = Path.GetDirectoryName(_path)!;
            Directory.CreateDirectory(directory);
            var tempPath = _path + ".tmp";
            await using (var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                await JsonSerializer.SerializeAsync(stream, entries, _options, cancellationToken);
                await stream.FlushAsync(cancellationToken);
            }

            File.Move(tempPath, _path, true);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task ClearAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (File.Exists(_path)) File.Delete(_path);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<List<HistoryEntry>> LoadWithoutLockAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_path)) return [];
        try
        {
            await using var stream = File.OpenRead(_path);
            return await JsonSerializer.DeserializeAsync<List<HistoryEntry>>(stream, _options, cancellationToken) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
