namespace OpenSolarMax.Game.UserData.Progress;

/// <summary>
/// 关卡进度服务接口
/// </summary>
public interface ILevelProgressService
{
    IModProgressCollection Mods { get; }
}
