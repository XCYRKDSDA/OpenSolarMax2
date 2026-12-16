using OpenSolarMax.Game.UserData.Progress;

namespace OpenSolarMax.Game.UserData;

/// <summary>
/// 用户数据服务
/// </summary>
internal sealed class UserDataService(ILevelProgressService levelProgress) : IUserDataService
{
    public ILevelProgressService LevelProgress => levelProgress;
}
