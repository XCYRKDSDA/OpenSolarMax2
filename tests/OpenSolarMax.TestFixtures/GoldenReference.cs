using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace OpenSolarMax.TestFixtures;

/// <summary>
/// 黄金参考图像素匹配。生成模式下写出参考图供人工审核，否则整幅像素与参考图逐像素比对。
/// 依赖软件光栅化的确定性，比对前确认渲染走 Mesa llvmpipe。须在设备线程上调用。
/// </summary>
public sealed class GoldenReference(
    GraphicsDevice device,
    int size,
    string referenceDirectory,
    string sourceDirectory,
    int channelTolerance = 2,
    int maxMismatchedPixels = 0
)
{
    /// <summary>
    /// 生成模式开关在设置 OSM_UPDATE_GOLDEN=1 时渲染并写出参考图供人工审核。
    /// </summary>
    public static bool UpdateGolden =>
        Environment.GetEnvironmentVariable("OSM_UPDATE_GOLDEN") == "1";

    /// <summary>
    /// 把渲染像素写出为黄金参考图 PNG。
    /// </summary>
    private void Save(Color[] pixels, string name)
    {
        using var texture = new Texture2D(device, size, size);
        texture.SetData(pixels);
        var path = Path.Combine(sourceDirectory, name + ".png");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var stream = File.Create(path);
        texture.SaveAsPng(stream, size, size);
    }

    /// <summary>
    /// 读取黄金参考图 PNG 的像素。
    /// </summary>
    private Color[] Load(string name)
    {
        var path = Path.Combine(referenceDirectory, name + ".png");
        Assert.True(
            File.Exists(path),
            $"缺少参考图 {path}；以 OSM_UPDATE_GOLDEN=1 生成并经人工审核后再比对。"
        );
        using var stream = File.OpenRead(path);
        using var texture = Texture2D.FromStream(device, stream);
        var pixels = new Color[texture.Width * texture.Height];
        texture.GetData(pixels);
        return pixels;
    }

    /// <summary>
    /// 生成模式下写出参考图；否则整幅像素与黄金参考图逐像素比对，
    /// 超出逐通道容差的像素数不超过上限。
    /// </summary>
    public void CompareOrGenerate(Color[] actual, string name)
    {
        // 像素匹配依赖软件光栅化的确定性：渲染由 SoftwareRendering 强制采用 Mesa llvmpipe，
        // 此处确认其生效，保证参考图逐字节可复现。
        Assert.True(
            device.Adapter.Description.Contains("llvmpipe"),
            "渲染未走 Mesa llvmpipe 软件光栅化器，像素参考图无法复现。"
        );
        if (UpdateGolden)
        {
            Save(actual, name);
            return;
        }
        var reference = Load(name);
        Assert.Equal(actual.Length, reference.Length);
        var mismatched = 0;
        for (var i = 0; i < actual.Length; i++)
        {
            var deviation = Math.Max(
                Math.Abs(actual[i].R - reference[i].R),
                Math.Max(
                    Math.Abs(actual[i].G - reference[i].G),
                    Math.Abs(actual[i].B - reference[i].B)
                )
            );
            if (deviation > channelTolerance)
                mismatched++;
        }
        Assert.True(
            mismatched <= maxMismatchedPixels,
            $"用例「{name}」有 {mismatched} 个像素超出容差 {channelTolerance}（上限 {maxMismatchedPixels}）。"
        );
    }
}
