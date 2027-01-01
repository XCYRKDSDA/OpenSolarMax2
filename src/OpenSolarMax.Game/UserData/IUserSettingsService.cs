using System.ComponentModel;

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
/// UI 尺寸档位的换算
/// </summary>
public static class UiScaleSizeExtensions
{
    public static float GetScale(this UiScaleSize size) =>
        size switch
        {
            UiScaleSize.Small => 0.8f,
            UiScaleSize.Medium => 1.0f,
            UiScaleSize.Large => 1.25f,
            _ => throw new ArgumentOutOfRangeException(nameof(size), size, "未知的 UI 尺寸档位"),
        };
}

/// <summary>
/// 用户设置服务接口，管理用户设置各项的读取与修改
/// </summary>
public interface IUserSettingsService
{
    /// <summary>
    /// 某一项设置被修改并保存之后触发，事件参数给出被修改的属性的名称
    /// </summary>
    event PropertyChangedEventHandler? PropertyChanged;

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
