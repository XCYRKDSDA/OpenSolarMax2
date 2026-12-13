namespace OpenSolarMax.Game.UserData.Progress;

/// <summary>
/// 单个模组的关卡进度
/// </summary>
public interface IModLevelProgress
{
    string? LastPlayedLevel { get; set; }

    ISet<string> ClearedLevels { get; }
}
