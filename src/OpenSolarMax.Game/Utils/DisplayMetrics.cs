using Microsoft.Xna.Framework;
using Nine.Screens;

namespace OpenSolarMax.Game.Utils;

/// <summary>
/// 根据屏幕显示状态与源码配置的 UI 缩放计算布局尺寸、绘制倍率和坐标换算。
/// </summary>
public static class DisplayMetrics
{
    public const int MinimumLogicalWidth = 960;
    public const int MinimumLogicalHeight = 540;

    // TODO: UI 缩放暂为源码常量，后续由 Settings 服务管理。
    public const float UiScale = 1f;

    /// <summary>
    /// 把最小逻辑尺寸按当前缩放因子换算为设备像素，并向上取整。
    /// </summary>
    public static Point GetMinimumDevicePixelSize(ScreenDisplayState screenDisplayState) =>
        new(
            (int)MathF.Ceiling(MinimumLogicalWidth * screenDisplayState.ScaleFactor),
            (int)MathF.Ceiling(MinimumLogicalHeight * screenDisplayState.ScaleFactor)
        );

    /// <summary>
    /// UI 布局尺寸 = 窗口逻辑尺寸 / 源码配置的 UI 缩放。
    /// </summary>
    public static Vector2 GetUiDesignViewportSize(
        ScreenDisplayState screenDisplayState,
        float uiScale
    ) => screenDisplayState.LogicalClientSize / uiScale;

    /// <summary>
    /// UI 绘制倍率 = 每个逻辑像素对应的设备像素数 × 源码 UI 缩放。
    /// </summary>
    public static float GetDrawScale(ScreenDisplayState screenDisplayState, float uiScale) =>
        screenDisplayState.ScaleFactor * uiScale;

    /// <summary>
    /// UI 坐标先换算为窗口逻辑坐标，再按 UI 缩放换算，确保设备像素和布局使用同一来源。
    /// </summary>
    public static Vector2 DeviceToUiDesign(
        ScreenDisplayState screenDisplayState,
        float uiScale,
        Vector2 position
    ) => screenDisplayState.DeviceToLogical(position) / uiScale;

    public static Vector2 UiDesignToDevice(
        ScreenDisplayState screenDisplayState,
        float uiScale,
        Vector2 position
    ) => position * GetDrawScale(screenDisplayState, uiScale);

    public static Vector2 LogicalToUiDesign(float uiScale, Vector2 position) => position / uiScale;

    public static Vector2 UiDesignToLogical(float uiScale, Vector2 position) => position * uiScale;
}
