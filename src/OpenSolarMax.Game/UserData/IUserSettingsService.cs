namespace OpenSolarMax.Game.UserData;

/// <summary>
/// UI 尺寸档位
/// </summary>
public enum UiScaleSize
{
    Small,
    Medium,
    Large,
}

/// <summary>
/// 用户设置服务接口，管理用户设置各项的读取与修改
/// </summary>
public interface IUserSettingsService
{
    /// <summary>
    /// 窗口宽度，单位为像素，不小于 <see cref="Utils.DisplayMetrics.MinimumWindowWidth"/>
    /// </summary>
    int WindowWidth { get; set; }

    /// <summary>
    /// 窗口高度，单位为像素，不小于 <see cref="Utils.DisplayMetrics.MinimumWindowHeight"/>
    /// </summary>
    int WindowHeight { get; set; }

    /// <summary>
    /// 是否全屏
    /// </summary>
    bool IsFullScreen { get; set; }

    /// <summary>
    /// 启动时窗口所在的显示器序号；为空表示使用系统当前指定的显示器
    /// </summary>
    int? DisplayIndex { get; set; }

    /// <summary>
    /// 音效音量，取值范围为 0 到 100 的整数
    /// </summary>
    int SfxVolume { get; set; }

    /// <summary>
    /// 音乐音量，取值范围为 0 到 100 的整数
    /// </summary>
    int MusicVolume { get; set; }

    /// <summary>
    /// 界面尺寸档位
    /// </summary>
    UiScaleSize UiScale { get; set; }
}
