using OpenSolarMax.Game.UserData.Display;
using OpenSolarMax.Game.UserData.Progress;

namespace OpenSolarMax.Game.UserData;

/// <summary>
/// 用户数据服务
/// </summary>
internal sealed class UserDataService(
    ILevelProgressService levelProgress,
    IDisplaySettingsService displaySettings
) : IUserDataService
{
    public ILevelProgressService LevelProgress => levelProgress;

    public IDisplaySettingsService DisplaySettings => displaySettings;
}
