using System.Text.Json;
using Zio;

namespace OpenSolarMax.Game.UserData.Progress;

/// <summary>
/// 关卡进度服务，管理关卡进度的读取与保存
/// </summary>
internal sealed class LevelProgressService : ILevelProgressService
{
    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        IncludeFields = true,
        WriteIndented = true,
    };

    private sealed class JsonProgressState
    {
        public Dictionary<string, JsonModProgressState> Mods { get; set; } =
            new(StringComparer.Ordinal);
    }

    private sealed class JsonModProgressState
    {
        public string? LastPlayedLevel { get; set; }

        public HashSet<string> ClearedLevels { get; set; } = new(StringComparer.Ordinal);
    }

    // 串行化保存，避免并发写入同一进度文件。
    private readonly object _sync = new();

    private readonly FileEntry _progressFile;

    private readonly ModProgressCollection _mods;

    public IModProgressCollection Mods => _mods;

    private static JsonProgressState ReadProgressState(FileEntry progressFile)
    {
        // 文件不存在时从空进度开始。
        if (!progressFile.Exists)
            return new JsonProgressState();

        using var stream = progressFile.Open(FileMode.Open, FileAccess.Read, FileShare.Read);
        return JsonSerializer.Deserialize<JsonProgressState>(stream, _jsonOptions)
            ?? throw new JsonException();
    }

    public LevelProgressService(IFolders folders)
    {
        _progressFile = new FileEntry(folders.UserData, "/Progress/level-progress.json");

        var jsonState = ReadProgressState(_progressFile);
        _mods = new ModProgressCollection(this);
        foreach (var pair in jsonState.Mods)
        {
            _mods.Add(
                pair.Key,
                new ModLevelProgress(this, pair.Value.LastPlayedLevel, pair.Value.ClearedLevels)
            );
        }
    }

    public void Save()
    {
        lock (_sync)
        {
            _progressFile.Directory.Create();

            // 转成独立快照，避免序列化依赖内部集合类型。
            var state = new JsonProgressState();
            foreach (var pair in _mods)
            {
                state.Mods.Add(
                    pair.Key,
                    new JsonModProgressState
                    {
                        LastPlayedLevel = pair.Value.LastPlayedLevel,
                        ClearedLevels = new HashSet<string>(
                            pair.Value.ClearedLevels,
                            StringComparer.Ordinal
                        ),
                    }
                );
            }

            // 临时文件与目标同目录，便于最后原子替换。
            var tempFile = new FileEntry(
                _progressFile.FileSystem,
                _progressFile.Directory.Path
                    / $".{Path.GetFileName(_progressFile.Path.ToString())}.{Guid.NewGuid():N}.tmp"
            );

            try
            {
                using (
                    var stream = tempFile.Open(FileMode.CreateNew, FileAccess.Write, FileShare.None)
                )
                {
                    JsonSerializer.Serialize(stream, state, _jsonOptions);
                    stream.Flush();
                }

                // Zio 0.17.0 的 ReplaceFile 实际由复制和删除组成，可能生成不完整文件。
                // 同目录移动依赖文件系统的原子重命名语义。
                File.Move(
                    tempFile.FileSystem.ConvertPathToInternal(tempFile.Path),
                    _progressFile.FileSystem.ConvertPathToInternal(_progressFile.Path),
                    true
                );
            }
            finally
            {
                // 保存失败时清理临时文件。
                if (tempFile.Exists)
                    tempFile.Delete();
            }
        }
    }
}
