using Microsoft.Xna.Framework;

namespace OpenSolarMax.Game.Utils;

/// <summary>
/// 根据设备像素客户区与 UI 缩放计算 UI 设计尺寸、绘制倍率和坐标换算。
/// </summary>
public static class DisplayMetrics
{
    public const int MinimumUiDesignWidth = 960;
    public const int MinimumUiDesignHeight = 540;

    /// <summary>
    /// 计算最小窗口客户区：最小 UI 设计尺寸按 UI 缩放换算并向上取整。
    /// </summary>
    public static Point GetMinimumWindowSize(float uiScale) =>
        new(
            (int)MathF.Ceiling(MinimumUiDesignWidth * uiScale),
            (int)MathF.Ceiling(MinimumUiDesignHeight * uiScale)
        );

    /// <summary>
    /// UI 设计尺寸 = 设备像素客户区 / UI 缩放，向上取整以覆盖整个窗口。
    /// </summary>
    public static Point GetUiDesignSize(Point windowSize, float uiScale) =>
        new((int)MathF.Ceiling(windowSize.X / uiScale), (int)MathF.Ceiling(windowSize.Y / uiScale));

    /// <summary>
    /// UI 绘制倍率 = UI 缩放。
    /// </summary>
    public static float GetDrawScale(float uiScale) => uiScale;

    /// <summary>
    /// 把设备像素客户区坐标换算为 UI 设计坐标。
    /// </summary>
    public static Vector2 DeviceToUiDesign(Vector2 position, float uiScale) => position / uiScale;

    /// <summary>
    /// 把 UI 设计坐标换算为设备像素客户区坐标。
    /// </summary>
    public static Vector2 UiDesignToDevice(Vector2 position, float uiScale) => position * uiScale;
}
