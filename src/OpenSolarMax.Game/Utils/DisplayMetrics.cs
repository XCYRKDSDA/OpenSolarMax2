using Microsoft.Xna.Framework;

namespace OpenSolarMax.Game.Utils;

/// <summary>
/// 根据设备像素客户区与运行时 UI 缩放选项计算基础缩放倍率、绘制倍率和 UI 设计尺寸。
/// </summary>
public static class DisplayMetrics
{
    public const int ReferenceWidth = 1920;
    public const int ReferenceHeight = 1080;

    public const int MinimumWindowWidth = 960;
    public const int MinimumWindowHeight = 540;

    /// <summary>
    /// 最小窗口客户区固定为 960×540。
    /// </summary>
    public static Point GetMinimumWindowSize() => new(MinimumWindowWidth, MinimumWindowHeight);

    /// <summary>
    /// 基础缩放倍率 k_0 = min(P_x / 1920, P_y / 1080)。
    /// </summary>
    public static float GetBaseScale(Point windowSize) =>
        MathF.Min(windowSize.X / (float)ReferenceWidth, windowSize.Y / (float)ReferenceHeight);

    /// <summary>
    /// UI 绘制倍率 k = u · k_0。
    /// </summary>
    public static float GetDrawScale(Point windowSize, float uiScale) =>
        uiScale * GetBaseScale(windowSize);

    /// <summary>
    /// UI 设计尺寸 = 设备像素客户区 / UI 绘制倍率，向上取整以覆盖整个窗口。
    /// </summary>
    public static Point GetUiDesignSize(Point windowSize, float uiScale)
    {
        var drawScale = GetDrawScale(windowSize, uiScale);
        return new(
            (int)MathF.Ceiling(windowSize.X / drawScale),
            (int)MathF.Ceiling(windowSize.Y / drawScale)
        );
    }
}
