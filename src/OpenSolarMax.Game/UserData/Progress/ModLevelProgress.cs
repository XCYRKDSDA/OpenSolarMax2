namespace OpenSolarMax.Game.UserData.Progress;

/// <summary>
/// 单个模组的关卡进度
/// </summary>
internal sealed class ModLevelProgress(
    LevelProgressService service,
    string? lastPlayedLevel = null,
    IEnumerable<string>? clearedLevels = null
) : IModLevelProgress
{
    private string? _lastPlayedLevel = lastPlayedLevel;

    private readonly AutoSaveLevelSet _clearedLevels = new(service, clearedLevels ?? []);

    public string? LastPlayedLevel
    {
        get => _lastPlayedLevel;
        set
        {
            if (_lastPlayedLevel == value)
                return;

            _lastPlayedLevel = value;
            service.Save();
        }
    }

    public ISet<string> ClearedLevels => _clearedLevels;
}
