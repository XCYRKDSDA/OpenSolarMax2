using Nine.Assets;
using Nine.Screens;
using OpenSolarMax.Game.Audio;

namespace OpenSolarMax.Game;

/// <summary>
/// 界面层依赖注入点
/// 包含全部后端服务（<see cref="IGameServices"/>），并补充界面专用依赖
/// </summary>
public interface IUiServices : IGameServices
{
    /// <summary>
    /// 全局资产管理器
    /// </summary>
    AssetsManager Assets { get; }

    /// <summary>
    /// 全局界面管理器
    /// </summary>
    ScreenManager ScreenManager { get; }

    /// <summary>
    /// 全局音频总线控制器集合
    /// </summary>
    AudioBusControllers AudioBuses { get; }

    /// <summary>
    /// 串行式后台加载调度器
    /// </summary>
    TaskScheduler BackgroundScheduler { get; }

    /// <summary>
    /// 运行时 UI 缩放选项
    /// </summary>
    float UiScale { get; }

    // TODO: 上述 UI 缩放属性和本事件后续应当由统一的配置管理器提供
    event EventHandler? UiScaleChanged;
}
