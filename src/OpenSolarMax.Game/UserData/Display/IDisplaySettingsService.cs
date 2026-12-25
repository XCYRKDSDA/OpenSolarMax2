namespace OpenSolarMax.Game.UserData.Display;

/// <summary>
/// 显示设置服务接口
/// </summary>
public interface IDisplaySettingsService
{
    int WindowWidth { get; set; }

    int WindowHeight { get; set; }

    bool IsFullScreen { get; set; }

    int? DisplayIndex { get; set; }
}
