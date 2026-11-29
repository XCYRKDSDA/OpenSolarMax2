using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace OpenSolarMax.TestFixtures;

/// <summary>
/// 离屏渲染读回与像素探针断言。渲染动作由调用方提供，本工具只负责目标切换、清屏与读回。
/// </summary>
public static class PixelCapture
{
    /// <summary>
    /// 把渲染动作绘制到离屏目标并获取像素。须在设备线程上调用。
    /// 传入裁剪矩形时，在切换到渲染目标之后设置设备裁剪矩形（切换目标会重置裁剪矩形）。
    /// </summary>
    public static Color[] Capture(
        GraphicsDevice device,
        int size,
        Color background,
        Action render,
        Rectangle? scissor = null
    )
    {
        using var target = new RenderTarget2D(
            device,
            size,
            size,
            false,
            SurfaceFormat.Color,
            DepthFormat.None
        );
        device.SetRenderTarget(target);
        device.Clear(background);
        if (scissor is { } rectangle)
            device.ScissorRectangle = rectangle;
        render();
        device.SetRenderTarget(null);
        var pixels = new Color[size * size];
        target.GetData(pixels);
        return pixels;
    }

    /// <summary>
    /// 断言指定世界坐标处的像素各颜色分量与期望值的偏差不超过容差。
    /// 探针以世界坐标给出，读取时按 Y 向上投影把 Y 翻转到像素行（像素行 = size - 世界 Y）。
    /// </summary>
    public static void AssertPixel(
        Color[] pixels,
        int size,
        int worldX,
        int worldY,
        Color expected,
        int tolerance
    )
    {
        var actual = pixels[(size - worldY) * size + worldX];
        Assert.True(
            Math.Abs(actual.R - expected.R) <= tolerance
                && Math.Abs(actual.G - expected.G) <= tolerance
                && Math.Abs(actual.B - expected.B) <= tolerance,
            $"世界 ({worldX}, {worldY}) 期望 {expected}（容差 {tolerance}），实际 {actual}"
        );
    }
}
