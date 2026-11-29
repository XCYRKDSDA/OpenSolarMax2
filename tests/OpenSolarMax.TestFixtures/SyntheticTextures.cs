using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSolarMax.TestFixtures;

/// <summary>
/// 程序化合成测试纹理，逐像素写入颜色，期望色值精确已知，无需外部资源文件。
/// </summary>
public static class SyntheticTextures
{
    /// <summary>
    /// 创建一张纯色纹理。
    /// </summary>
    public static Texture2D SolidTexture(GraphicsDevice device, int width, int height, Color color)
    {
        var texture = new Texture2D(device, width, height);
        var pixels = new Color[width * height];
        Array.Fill(pixels, color);
        texture.SetData(pixels);
        return texture;
    }

    /// <summary>
    /// 创建一张字母 F 图案纹理。白色字形覆盖在指定底色上，按尺寸缩放字形掩码。
    /// F 上下翻转、左右镜像、任意旋转都不与自身重合，能把朝向错误带进画面，
    /// 供像素匹配用例暴露纯白对称纹理检不出的翻转与旋转方向错误。
    /// </summary>
    public static Texture2D PatternTexture(
        GraphicsDevice device,
        int width,
        int height,
        Color background
    )
    {
        // 字形掩码自上而下五行，1 为字形、0 为底色。
        string[] glyph = ["1111", "1000", "1110", "1000", "1000"];
        var glyphWidth = glyph[0].Length;
        var glyphHeight = glyph.Length;
        var texture = new Texture2D(device, width, height);
        var pixels = new Color[width * height];
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var cellX = x * glyphWidth / width;
            var cellY = y * glyphHeight / height;
            pixels[y * width + x] = glyph[cellY][cellX] == '1' ? Color.White : background;
        }
        texture.SetData(pixels);
        return texture;
    }
}
