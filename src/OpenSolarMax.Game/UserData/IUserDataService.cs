using OpenSolarMax.Game.UserData.Display;
using OpenSolarMax.Game.UserData.Progress;

namespace OpenSolarMax.Game.UserData;

/// <summary>
/// 用户数据服务接口
/// </summary>
public interface IUserDataService
{
    ILevelProgressService LevelProgress { get; }

    IDisplaySettingsService DisplaySettings { get; }
}
