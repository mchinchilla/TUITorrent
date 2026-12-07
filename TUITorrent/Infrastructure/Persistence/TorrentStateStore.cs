using System.Text.Json;
using TUITorrent.Domain.Enums;
using TUITorrent.Infrastructure.Daemon;

namespace TUITorrent.Infrastructure.Persistence;

public sealed record PersistedTorrent(
    string Id,
    string Source,
    string SourceDisplay,
    string OutputDirectory,
    bool SeedAfterDownload,
    TorrentPriority Priority,
    bool WasDownloading,
    DateTime AddedAt);

public sealed class TorrentStateStore
{
    private static readonly string StateFilePath = Path.Combine(DaemonPaths.ConfigDir, "torrents.json");
    private static readonly string TorrentCacheDir = Path.Combine(DaemonPaths.ConfigDir, "torrents");

    public static string GetCachedTorrentPath(string id) =>
        Path.Combine(TorrentCacheDir, $"{id}.torrent");

    public async Task SaveAsync(List<PersistedTorrent> torrents)
    {
        Directory.CreateDirectory(DaemonPaths.ConfigDir);

        // Write to a temp file and atomically swap it in, so a crash or kill
        // mid-write never leaves a truncated torrents.json behind.
        var tempPath = StateFilePath + ".tmp";
        await using (var stream = File.Create(tempPath))
        {
            await JsonSerializer.SerializeAsync(
                stream, torrents, PersistenceJsonContext.Default.ListPersistedTorrent);
        }

        File.Move(tempPath, StateFilePath, overwrite: true);
    }

    public async Task<List<PersistedTorrent>> LoadAsync()
    {
        if (!File.Exists(StateFilePath))
            return [];

        await using var stream = File.OpenRead(StateFilePath);
        return await JsonSerializer.DeserializeAsync(
                   stream, PersistenceJsonContext.Default.ListPersistedTorrent) ?? [];
    }

    public async Task CacheTorrentFileAsync(string id, byte[] torrentBytes)
    {
        Directory.CreateDirectory(TorrentCacheDir);
        await File.WriteAllBytesAsync(GetCachedTorrentPath(id), torrentBytes);
    }

    public void DeleteCachedTorrentFile(string id)
    {
        var path = GetCachedTorrentPath(id);
        if (File.Exists(path))
            File.Delete(path);
    }
}
