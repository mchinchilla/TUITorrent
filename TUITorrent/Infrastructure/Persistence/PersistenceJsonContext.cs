using System.Text.Json.Serialization;
using TUITorrent.Application.Models;

namespace TUITorrent.Infrastructure.Persistence;

/// <summary>
/// Source-generated (reflection-free, trim/AOT-safe) metadata for the files
/// persisted under ~/.config/tuitorrent (settings.json, torrents.json).
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    WriteIndented = true,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(AppSettings))]
[JsonSerializable(typeof(List<PersistedTorrent>))]
internal sealed partial class PersistenceJsonContext : JsonSerializerContext;
