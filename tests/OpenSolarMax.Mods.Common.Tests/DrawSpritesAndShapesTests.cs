// 精灵与形状绘制
//
// DrawSpritesAndShapesSystem 把世界中的精灵与形状实体绘制到相机。它按深度排序实体，
// 对每个相机以世界到 NDC 的投影开启批处理，逐个绘制精灵纹理四边形与形状几何，
// 并应用掩膜颜色、混合模式、billboard 投影与裁剪测试。
//
// - 精灵纹理的锚点位于实体的世界位置，四边形跟随锚点、位置偏移与旋转摆放。
// - 精灵四边形尺寸由 Size 与 VirtualFrame 的比值、Scale 与 SpriteScaling 决定。
// - 精灵像素颜色等于纹理颜色乘以 Color、Alpha 与 Opacity 的掩膜。
// - 精灵只绘制 Bounds 选取的纹理子区域。
// - 形状按几何类型绘制，位置跟随实体变换，尺寸跟随 Scale 与 SpriteScaling，颜色跟随 Fill、Border、Alpha 与 Opacity。
// - 形状描边支持虚线样式，虚线段数沿周长固定，实线占比可调。
// - Alpha 与 Additive 两种混合模式产生不同的叠加结果。
// - Billboard 把三维旋转投影到二维平面后再绘制。
// - 实体按 Translation.Z 升序绘制，后绘制者覆盖先绘制者。
// - 纹理为空的精灵被跳过。
// - 同一实体的精灵与形状都被绘制。
// - 启用裁剪测试时绘制被限制在设备裁剪矩形内。

using Apos.Shapes;
using Arch.Core;
using Arch.Core.Extensions;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Nine.Graphics;
using OpenSolarMax.Game.Modding.UI;
using OpenSolarMax.Game.TestFixtures;
using OpenSolarMax.Mods.Common.Components;
using OpenSolarMax.Mods.Common.Systems;
using OpenSolarMax.TestFixtures;

namespace OpenSolarMax.Mods.Common.Tests;

public class DrawSpritesAndShapesTests
{
    // 渲染目标边长。世界到 NDC 采用同尺寸正交投影，使得世界坐标与像素坐标一比一。
    private const int Size = 64;

    // 清屏背景色，与白色、红色等绘制颜色明显区分，便于探针区分绘制区域与背景区域。
    private static readonly Color Background = new(32, 32, 32);

    // F 图案纹理的底色，与白色字形及清屏背景都明显区分，使得字形轮廓清晰可辨。
    private static readonly Color PatternBackground = new(64, 72, 80);

    // 实心探针容差用于容纳覆盖率舍入，实心像素可能读取为 254 而非 255，留几个字节裕量。
    // 背景与绘制色相差悬殊，该容差远小于信号本身。
    private const int FilledTolerance = 4;

    private readonly GraphicsDeviceFixture _deviceFixture;
    private readonly ShapeBatch _batch;

    public DrawSpritesAndShapesTests(GraphicsDeviceFixture deviceFixture)
    {
        _deviceFixture = deviceFixture;
        // 批处理在设备线程上构造一次，以便各用例复用；系统每次更新自行 Begin/End。
        _batch = deviceFixture.Run(() => new ShapeBatch(deviceFixture.GraphicsDevice));
        _golden = new GoldenReference(
            deviceFixture.GraphicsDevice,
            Size,
            ReferenceDirectory,
            SourceReferenceDirectory
        );
    }

    /// <summary>
    /// 世界到 NDC 的正交投影把世界 (x, y) 映射到像素 (x, Size - y)，Y 向上，一比一。
    /// 与真实相机投影同向（Y 向上），使得系统的顺时针剔除状态保留正面三角形。
    /// </summary>
    private static Matrix WorldToNdc => Matrix.CreateOrthographicOffCenter(0, Size, 0, Size, -1, 1);

    /// <summary>
    /// 黄金参考图读取目录是随构建复制到输出目录的 TestData。
    /// </summary>
    private static string ReferenceDirectory =>
        Path.Combine(AppContext.BaseDirectory, "TestData", nameof(DrawSpritesAndShapesTests));

    /// <summary>
    /// 黄金参考图源码目录沿目录上溯找到测试工程文件，写入其 TestData 以便提交。
    /// </summary>
    private static string SourceReferenceDirectory
    {
        get
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (
                dir is not null
                && !File.Exists(Path.Combine(dir.FullName, "OpenSolarMax.Mods.Common.Tests.csproj"))
            )
                dir = dir.Parent;
            Assert.NotNull(dir);
            var path = Path.Combine(dir!.FullName, "TestData", nameof(DrawSpritesAndShapesTests));
            Directory.CreateDirectory(path);
            return path;
        }
    }

    private readonly GoldenReference _golden;

    /// <summary>
    /// 把世界绘制到离屏目标并获取像素。须在设备线程上调用。
    /// </summary>
    private Color[] Render(World world, Rectangle? scissor = null) =>
        PixelCapture.Capture(
            _deviceFixture.GraphicsDevice,
            Size,
            Background,
            () => new DrawSpritesAndShapesSystem(world, _batch).Update(),
            scissor
        );

    /// <summary>
    /// 探针记录世界坐标、期望颜色与容差。期望颜色由规格手工推导，以字面量固定。
    /// </summary>
    public sealed record Probe(int WorldX, int WorldY, Color Expected, int Tolerance);

    /// <summary>
    /// 纹理规格包含宽、高与填充颜色。探针用例按填充颜色构造纯色纹理；
    /// 像素匹配用例只取宽高，纹理改用不对称 F 图案。
    /// </summary>
    public sealed record TextureSpec(int Width, int Height, Color Color);

    /// <summary>
    /// 精灵用例携带纹理规格（为空表示空纹理）、子区域 bounds 与锚点、精灵组件、
    /// 渲染设置、可选裁剪矩形、探针列表。实体固定位于世界 (32, 32)。
    /// 像素匹配用例忽略探针列表，改用与用例名同名的黄金参考图。
    /// </summary>
    public sealed record SpriteCase(
        TextureSpec? Texture,
        Rectangle Bounds,
        Vector2 Anchor,
        Sprite Sprite,
        RenderSettings Settings,
        Rectangle? Scissor,
        Probe[] Probes
    );

    /// <summary>
    /// 形状用例携带形状组件与探针列表。实体固定位于世界 (32, 32)。
    /// 像素匹配用例忽略探针列表，改用与用例名同名的黄金参考图。
    /// </summary>
    public sealed record ShapeCase(Shape Shape, Probe[] Probes);

    /// <summary>
    /// 默认精灵的尺寸等于 8×8 纹理使缩放为一，关闭 billboard。
    /// </summary>
    private static Sprite DefaultSprite => new() { Size = new Vector2(8, 8), Billboard = false };

    /// <summary>
    /// 默认精灵用例采用白色 8×8 纹理、居中锚点、默认渲染设置、无裁剪。
    /// 各用例在此基础上以 with 表达式覆盖差异字段。
    /// </summary>
    private static SpriteCase DefaultSpriteCase =>
        new(
            new TextureSpec(8, 8, Color.White),
            new Rectangle(0, 0, 8, 8),
            new Vector2(4, 4),
            DefaultSprite,
            new RenderSettings(),
            null,
            []
        );

    /// <summary>
    /// 精灵像素匹配用例覆盖锚点、位置偏移、旋转、尺寸与各级缩放、裁剪。
    /// 这些是连续几何位姿，整幅画面与黄金参考图比对，能抓住细微偏移。
    /// </summary>
    public static TheoryData<string, SpriteCase> SpriteGoldenCases =>
        new()
        {
            { "居中锚点把四边形摆在实体周围", DefaultSpriteCase },
            {
                "左上锚点把四边形摆在实体右下方",
                DefaultSpriteCase with
                {
                    Anchor = new Vector2(0, 0),
                }
            },
            {
                "右下锚点把四边形摆在实体左上方",
                DefaultSpriteCase with
                {
                    Anchor = new Vector2(8, 8),
                }
            },
            {
                "水平居中垂直顶部锚点把四边形摆在实体下方",
                DefaultSpriteCase with
                {
                    Anchor = new Vector2(4, 0),
                }
            },
            {
                "按位置偏移摆放精灵",
                DefaultSpriteCase with
                {
                    Sprite = DefaultSprite with { Position = new Vector2(5, 0) },
                }
            },
            {
                "按旋转摆放精灵",
                DefaultSpriteCase with
                {
                    Texture = new TextureSpec(16, 8, Color.White),
                    Bounds = new Rectangle(0, 0, 16, 8),
                    Anchor = new Vector2(8, 4),
                    Sprite = DefaultSprite with
                    {
                        Size = new Vector2(16, 8),
                        Rotation = MathF.PI / 2,
                    },
                }
            },
            {
                "按尺寸与缩放摆放精灵",
                DefaultSpriteCase with
                {
                    Sprite = DefaultSprite with { Size = new Vector2(16, 16) },
                }
            },
            {
                "按精灵缩放系数摆放精灵",
                DefaultSpriteCase with
                {
                    Sprite = DefaultSprite with { Scale = new Vector2(2, 2) },
                }
            },
            {
                "按相机缩放系数摆放精灵",
                DefaultSpriteCase with
                {
                    Settings = new RenderSettings { SpriteScaling = 2 },
                }
            },
            {
                "按裁剪矩形限制绘制",
                DefaultSpriteCase with
                {
                    Settings = new RenderSettings { ScissorTestEnable = true },
                    Scissor = new Rectangle(0, 0, 16, 16),
                }
            },
        };

    [Theory]
    [MemberData(nameof(SpriteGoldenCases))]
    public void 匹配精灵渲染图像(string caseName, SpriteCase data)
    {
        _deviceFixture.Run(() =>
        {
            // 数据准备阶段，按用例尺寸构造不对称 F 图案纹理与子区域，相机与位于 (32, 32) 的实体，
            // 实体携带用例给定的精灵组件。F 图案把朝向信息带进画面，使翻转与旋转方向错误可被像素匹配检出。
            var device = _deviceFixture.GraphicsDevice;
            using var texture = data.Texture is { } spec
                ? SyntheticTextures.PatternTexture(
                    device,
                    spec.Width,
                    spec.Height,
                    PatternBackground
                )
                : null;
            var region = texture is null
                ? null
                : new TextureRegion(texture, data.Bounds, data.Anchor);
            var world = World.Create();
            RenderEntities.AddCamera(world, data.Settings, WorldToNdc);
            var entity = RenderEntities.AddDrawable(world, new Vector3(32, 32, 0));
            entity.Add(data.Sprite with { Texture = region });

            // 执行被测功能，绘制一帧并获取像素；裁剪矩形在切换渲染目标后生效，随后恢复设备裁剪矩形。
            var previousScissor = device.ScissorRectangle;
            var pixels = Render(world, data.Scissor);
            device.ScissorRectangle = previousScissor;

            // 断言整幅像素与人工审核的黄金参考图一致。
            _golden.CompareOrGenerate(pixels, caseName);
        });
    }

    /// <summary>
    /// 精灵探针用例覆盖掩膜颜色、透明度淡化、相机不透明度淡化、空纹理跳过。
    /// 这些是离散颜色事实，断言指定坐标的像素颜色。
    /// </summary>
    public static TheoryData<string, SpriteCase> SpriteProbeCases =>
        new()
        {
            {
                "按掩膜颜色着色精灵",
                DefaultSpriteCase with
                {
                    Sprite = DefaultSprite with { Color = Color.Red },
                    Probes = [new Probe(32, 32, Color.Red, FilledTolerance)],
                }
            },
            {
                "按透明度淡化精灵",
                DefaultSpriteCase with
                {
                    Sprite = DefaultSprite with { Alpha = 0 },
                    Probes = [new Probe(32, 32, Background, 0)],
                }
            },
            {
                "按相机不透明度淡化精灵",
                DefaultSpriteCase with
                {
                    Settings = new RenderSettings { Opacity = 0 },
                    Probes = [new Probe(32, 32, Background, 0)],
                }
            },
            {
                "跳过空纹理精灵",
                DefaultSpriteCase with
                {
                    Texture = null,
                    Probes = [new Probe(32, 32, Background, 0)],
                }
            },
        };

    [Theory]
    [MemberData(nameof(SpriteProbeCases))]
    public void 验证精灵颜色事实(string caseName, SpriteCase data)
    {
        _deviceFixture.Run(() =>
        {
            // 数据准备阶段，按用例规格构造纯色纹理与子区域，相机与位于 (32, 32) 的实体，
            // 实体携带用例给定的精灵组件；纹理规格为空时精灵纹理为空。
            var device = _deviceFixture.GraphicsDevice;
            using var texture = data.Texture is { } spec
                ? SyntheticTextures.SolidTexture(device, spec.Width, spec.Height, spec.Color)
                : null;
            var region = texture is null
                ? null
                : new TextureRegion(texture, data.Bounds, data.Anchor);
            var world = World.Create();
            RenderEntities.AddCamera(world, data.Settings, WorldToNdc);
            var entity = RenderEntities.AddDrawable(world, new Vector3(32, 32, 0));
            entity.Add(data.Sprite with { Texture = region });

            // 执行被测功能，绘制一帧并获取像素。
            var pixels = Render(world);

            // 断言每个探针位置的像素与期望颜色在容差内一致。
            foreach (var probe in data.Probes)
                PixelCapture.AssertPixel(
                    pixels,
                    Size,
                    probe.WorldX,
                    probe.WorldY,
                    probe.Expected,
                    probe.Tolerance
                );
        });
    }

    /// <summary>
    /// 形状像素匹配用例覆盖圆、圆缩放、圆环、圆弧、线段、椭圆、矩形，
    /// 各描边几何的虚线形态，以及圆环虚线段数与实线占比的参数效果。
    /// 这些是连续几何位姿，整幅画面与黄金参考图比对。
    /// </summary>
    public static TheoryData<string, ShapeCase> ShapeGoldenCases =>
        new()
        {
            {
                "绘制圆形",
                new ShapeCase(
                    new Shape
                    {
                        Geometry = new Shape.Circle(Vector2.Zero, 8),
                        Fill = Color.White,
                        Billboard = false,
                    },
                    []
                )
            },
            {
                "按缩放绘制圆形",
                new ShapeCase(
                    new Shape
                    {
                        Geometry = new Shape.Circle(Vector2.Zero, 8),
                        Fill = Color.White,
                        Scale = 2,
                        Billboard = false,
                    },
                    []
                )
            },
            {
                "绘制圆环",
                new ShapeCase(
                    new Shape
                    {
                        Geometry = new Shape.Circle(Vector2.Zero, 10),
                        Fill = Color.Transparent,
                        Border = Color.White,
                        BorderThickness = 2,
                        Billboard = false,
                    },
                    []
                )
            },
            {
                "绘制圆弧",
                new ShapeCase(
                    new Shape
                    {
                        Geometry = new Shape.Arc(Vector2.Zero, 10, 0, MathF.PI / 2),
                        Fill = Color.Transparent,
                        Border = Color.White,
                        BorderThickness = 2,
                        Billboard = false,
                    },
                    []
                )
            },
            {
                "绘制线段",
                new ShapeCase(
                    new Shape
                    {
                        Geometry = new Shape.Line(-10, 10),
                        Fill = Color.Transparent,
                        Border = Color.White,
                        BorderThickness = 2,
                        Billboard = false,
                    },
                    []
                )
            },
            {
                "绘制椭圆",
                new ShapeCase(
                    new Shape
                    {
                        Geometry = new Shape.Ellipse(Vector2.Zero, 12, 6),
                        Fill = Color.Transparent,
                        Border = Color.White,
                        BorderThickness = 2,
                        Billboard = false,
                    },
                    []
                )
            },
            {
                "绘制矩形",
                new ShapeCase(
                    new Shape
                    {
                        Geometry = new Shape.Rectangle(Vector2.Zero, new Vector2(16, 16)),
                        Fill = Color.Transparent,
                        Border = Color.White,
                        BorderThickness = 2,
                        Billboard = false,
                    },
                    []
                )
            },
            {
                "绘制虚线圆环",
                new ShapeCase(
                    new Shape
                    {
                        Geometry = new Shape.Circle(Vector2.Zero, 10),
                        Fill = Color.Transparent,
                        Border = Color.White,
                        BorderThickness = 2,
                        Dash = DashStyle.FromCount(8, 0.5f),
                        Billboard = false,
                    },
                    []
                )
            },
            {
                "绘制虚线圆弧",
                new ShapeCase(
                    new Shape
                    {
                        Geometry = new Shape.Arc(Vector2.Zero, 10, 0, MathF.PI / 2),
                        Fill = Color.Transparent,
                        Border = Color.White,
                        BorderThickness = 2,
                        Dash = DashStyle.FromCount(3, 0.5f),
                        Billboard = false,
                    },
                    []
                )
            },
            {
                "绘制虚线线段",
                new ShapeCase(
                    new Shape
                    {
                        Geometry = new Shape.Line(-10, 10),
                        Fill = Color.Transparent,
                        Border = Color.White,
                        BorderThickness = 2,
                        Dash = DashStyle.FromCount(4, 0.5f),
                        Billboard = false,
                    },
                    []
                )
            },
            {
                "绘制虚线椭圆",
                new ShapeCase(
                    new Shape
                    {
                        Geometry = new Shape.Ellipse(Vector2.Zero, 12, 6),
                        Fill = Color.Transparent,
                        Border = Color.White,
                        BorderThickness = 2,
                        Dash = DashStyle.FromCount(8, 0.5f),
                        Billboard = false,
                    },
                    []
                )
            },
            {
                "绘制虚线矩形",
                new ShapeCase(
                    new Shape
                    {
                        Geometry = new Shape.Rectangle(Vector2.Zero, new Vector2(16, 16)),
                        Fill = Color.Transparent,
                        Border = Color.White,
                        BorderThickness = 2,
                        Dash = DashStyle.FromCount(8, 0.5f),
                        Billboard = false,
                    },
                    []
                )
            },
            {
                "绘制段数加倍的虚线圆环",
                new ShapeCase(
                    new Shape
                    {
                        Geometry = new Shape.Circle(Vector2.Zero, 10),
                        Fill = Color.Transparent,
                        Border = Color.White,
                        BorderThickness = 2,
                        Dash = DashStyle.FromCount(16, 0.5f),
                        Billboard = false,
                    },
                    []
                )
            },
            {
                "绘制实线占四分之一的虚线圆环",
                new ShapeCase(
                    new Shape
                    {
                        Geometry = new Shape.Circle(Vector2.Zero, 10),
                        Fill = Color.Transparent,
                        Border = Color.White,
                        BorderThickness = 2,
                        Dash = DashStyle.FromCount(8, 0.25f),
                        Billboard = false,
                    },
                    []
                )
            },
            {
                "绘制实线占四分之三的虚线圆环",
                new ShapeCase(
                    new Shape
                    {
                        Geometry = new Shape.Circle(Vector2.Zero, 10),
                        Fill = Color.Transparent,
                        Border = Color.White,
                        BorderThickness = 2,
                        Dash = DashStyle.FromCount(8, 0.75f),
                        Billboard = false,
                    },
                    []
                )
            },
        };

    [Theory]
    [MemberData(nameof(ShapeGoldenCases))]
    public void 匹配形状渲染图像(string caseName, ShapeCase data)
    {
        _deviceFixture.Run(() =>
        {
            // 数据准备阶段，相机与位于 (32, 32) 的实体，实体携带用例给定的形状组件。
            var world = World.Create();
            RenderEntities.AddCamera(world, new RenderSettings(), WorldToNdc);
            var entity = RenderEntities.AddDrawable(world, new Vector3(32, 32, 0));
            entity.Add(data.Shape);

            // 执行被测功能，绘制一帧并获取像素。
            var pixels = Render(world);

            // 断言整幅像素与人工审核的黄金参考图一致。
            _golden.CompareOrGenerate(pixels, caseName);
        });
    }

    [Fact]
    public void 验证形状填充颜色()
    {
        _deviceFixture.Run(() =>
        {
            // 数据准备阶段，红色填充半径 8 圆，实体位于 (32, 32)，圆心像素应为红色。
            var world = World.Create();
            RenderEntities.AddCamera(world, new RenderSettings(), WorldToNdc);
            var entity = RenderEntities.AddDrawable(world, new Vector3(32, 32, 0));
            entity.Add(
                new Shape
                {
                    Geometry = new Shape.Circle(Vector2.Zero, 8),
                    Fill = Color.Red,
                    Billboard = false,
                }
            );

            // 执行被测功能，绘制一帧并获取像素。
            var pixels = Render(world);

            // 断言圆心像素为红色填充。
            PixelCapture.AssertPixel(pixels, Size, 32, 32, Color.Red, FilledTolerance);
        });
    }

    [Fact]
    public void 选取纹理子区域()
    {
        _deviceFixture.Run(() =>
        {
            // 数据准备阶段，8×8 纹理左半红色右半蓝色，Bounds 选取左半 (0,0,4,8)，
            // 居中锚点 (2,4)，实体位于 (32, 32)，四边形应显示红色。
            var device = _deviceFixture.GraphicsDevice;
            using var texture = new Texture2D(device, 8, 8);
            var pixels = new Color[64];
            for (var y = 0; y < 8; y++)
            for (var x = 0; x < 8; x++)
                pixels[y * 8 + x] = x < 4 ? Color.Red : Color.Blue;
            texture.SetData(pixels);
            var region = new TextureRegion(texture, new Rectangle(0, 0, 4, 8), new Vector2(2, 4));
            var world = World.Create();
            RenderEntities.AddCamera(world, new RenderSettings(), WorldToNdc);
            var entity = RenderEntities.AddDrawable(world, new Vector3(32, 32, 0));
            entity.Add(
                new Sprite
                {
                    Texture = region,
                    Size = new Vector2(4, 8),
                    Billboard = false,
                }
            );

            // 执行被测功能，绘制一帧并获取像素。
            var rendered = Render(world);

            // 断言选取左半子区域时四边形中心像素为红色。
            PixelCapture.AssertPixel(rendered, Size, 32, 32, Color.Red, FilledTolerance);
        });
    }

    [Fact]
    public void 按分数透明度混合精灵()
    {
        _deviceFixture.Run(() =>
        {
            // 数据准备阶段，白色 8×8 纹理居中锚点，实体位于 (32, 32)，Alpha 为 0.5。
            var device = _deviceFixture.GraphicsDevice;
            using var texture = SyntheticTextures.SolidTexture(device, 8, 8, Color.White);
            var region = new TextureRegion(texture, new Rectangle(0, 0, 8, 8), new Vector2(4, 4));
            var world = World.Create();
            RenderEntities.AddCamera(world, new RenderSettings(), WorldToNdc);
            var entity = RenderEntities.AddDrawable(world, new Vector3(32, 32, 0));
            entity.Add(
                new Sprite
                {
                    Texture = region,
                    Size = new Vector2(8, 8),
                    Alpha = 0.5f,
                    Billboard = false,
                }
            );

            // 执行被测功能，绘制一帧并获取像素。
            var pixels = Render(world);

            // 断言中心像素等于按标准 Alpha 混合公式独立推导的期望颜色。
            // 期望 = 源(255)×0.5 + 背景(32)×0.5 = 143.5，取整 (143, 143, 143)；
            // 容差吸收掩膜量化与 GPU 定点混合的舍入。
            PixelCapture.AssertPixel(
                pixels,
                Size,
                32,
                32,
                new Color(143, 143, 143),
                FilledTolerance
            );
        });
    }

    [Fact(
        Skip = "世界文本路径上下镜像（DrawString 按 Y 向下排字而世界投影 Y 向上），待修复后启用并生成正确真值。"
    )]
    public void 匹配文本渲染图像()
    {
        _deviceFixture.Run(() =>
        {
            // 数据准备阶段，白色文本「SolarMax」，字号 10，左上对齐于 (0,0)，实体位于世界 (4, 40)，
            // 使整串字形落在画面内。
            var fontBytes = File.ReadAllBytes(
                Path.Combine(
                    AppContext.BaseDirectory,
                    "TestData",
                    "DrawSpritesAndShapesTests",
                    "Downlink.ttf"
                )
            );
            var font = new ShapeFont(fontBytes);
            var world = World.Create();
            RenderEntities.AddCamera(world, new RenderSettings(), WorldToNdc);
            var entity = RenderEntities.AddDrawable(world, new Vector3(4, 40, 0));
            entity.Add(
                new Shape
                {
                    Geometry = new Shape.Text(Vector2.Zero, "SolarMax", 10, font),
                    Fill = Color.White,
                    Billboard = false,
                }
            );

            // 执行被测功能，绘制一帧并获取像素。
            var pixels = Render(world);

            // 断言整幅像素与人工审核的黄金参考图一致。
            _golden.CompareOrGenerate(pixels, nameof(匹配文本渲染图像));
        });
    }

    [Fact]
    public void 按加法混合叠加精灵()
    {
        _deviceFixture.Run(() =>
        {
            // 数据准备阶段，两张中灰 (128) 8×8 纹理居中锚点，实体均位于 (32, 32)，混合模式为 Additive。
            // 中灰两次加法叠加 128+128 饱和为白，该饱和白色是加法混合的特征结果。
            var device = _deviceFixture.GraphicsDevice;
            using var texture = SyntheticTextures.SolidTexture(
                device,
                8,
                8,
                new Color(128, 128, 128)
            );
            var region = new TextureRegion(texture, new Rectangle(0, 0, 8, 8), new Vector2(4, 4));
            var world = World.Create();
            RenderEntities.AddCamera(world, new RenderSettings(), WorldToNdc);
            var first = RenderEntities.AddDrawable(world, new Vector3(32, 32, 0));
            first.Add(
                new Sprite
                {
                    Texture = region,
                    Size = new Vector2(8, 8),
                    Blend = SpriteBlend.Additive,
                    Billboard = false,
                }
            );
            var second = RenderEntities.AddDrawable(world, new Vector3(32, 32, 0));
            second.Add(
                new Sprite
                {
                    Texture = region,
                    Size = new Vector2(8, 8),
                    Blend = SpriteBlend.Additive,
                    Billboard = false,
                }
            );

            // 执行被测功能，绘制一帧并获取像素。
            var pixels = Render(world);

            // 断言中心像素为饱和白色，该亮度由两次加法叠加产生，确认采用加法混合。
            PixelCapture.AssertPixel(pixels, Size, 32, 32, Color.White, FilledTolerance);
        });
    }

    [Fact]
    public void 匹配billboard渲染图像()
    {
        _deviceFixture.Run(() =>
        {
            // 数据准备阶段，F 图案 16×8 纹理居中锚点，实体位于 (32, 32) 且绕 X 轴翻转半圈，
            // Billboard 开启时三维旋转投影到二维；F 图案使翻转方向可被像素匹配检出。
            var device = _deviceFixture.GraphicsDevice;
            using var texture = SyntheticTextures.PatternTexture(device, 16, 8, PatternBackground);
            var region = new TextureRegion(texture, new Rectangle(0, 0, 16, 8), new Vector2(8, 4));
            var world = World.Create();
            RenderEntities.AddCamera(world, new RenderSettings(), WorldToNdc);
            var entity = world.Create();
            entity.Add(
                new AbsoluteTransform(
                    new Vector3(32, 32, 0),
                    Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI)
                )
            );
            entity.Add(
                new Sprite
                {
                    Texture = region,
                    Size = new Vector2(16, 8),
                    Billboard = true,
                }
            );

            // 执行被测功能，绘制一帧并获取像素。
            var pixels = Render(world);

            // 断言整幅像素与人工审核的黄金参考图一致。
            _golden.CompareOrGenerate(pixels, nameof(匹配billboard渲染图像));
        });
    }

    [Fact]
    public void 按深度排序覆盖精灵()
    {
        _deviceFixture.Run(() =>
        {
            // 数据准备阶段，两张 8×8 纹理居中锚点，实体均位于 (32, 32)，红色实体 Z=0、
            // 蓝色实体 Z=1，按 Z 升序先红后蓝，蓝色覆盖红色。
            var device = _deviceFixture.GraphicsDevice;
            using var redTexture = SyntheticTextures.SolidTexture(device, 8, 8, Color.Red);
            using var blueTexture = SyntheticTextures.SolidTexture(device, 8, 8, Color.Blue);
            var redRegion = new TextureRegion(
                redTexture,
                new Rectangle(0, 0, 8, 8),
                new Vector2(4, 4)
            );
            var blueRegion = new TextureRegion(
                blueTexture,
                new Rectangle(0, 0, 8, 8),
                new Vector2(4, 4)
            );
            var world = World.Create();
            RenderEntities.AddCamera(world, new RenderSettings(), WorldToNdc);
            var red = RenderEntities.AddDrawable(world, new Vector3(32, 32, 0));
            red.Add(
                new Sprite
                {
                    Texture = redRegion,
                    Size = new Vector2(8, 8),
                    Billboard = false,
                }
            );
            var blue = RenderEntities.AddDrawable(world, new Vector3(32, 32, 1));
            blue.Add(
                new Sprite
                {
                    Texture = blueRegion,
                    Size = new Vector2(8, 8),
                    Billboard = false,
                }
            );

            // 执行被测功能，绘制一帧并获取像素。
            var pixels = Render(world);

            // 断言重叠中心像素为后绘制的蓝色。
            PixelCapture.AssertPixel(pixels, Size, 32, 32, Color.Blue, FilledTolerance);
        });
    }

    [Fact]
    public void 同时绘制同一实体的精灵与形状()
    {
        _deviceFixture.Run(() =>
        {
            // 数据准备阶段，同一实体位于 (32, 32)，携带白色 8×8 精灵（位置偏移 (10, 0)）与红色半径 8 圆。
            // 两者部分重叠且各有独占区域，使精灵与形状是否被绘制都能被探针独立确认。
            var device = _deviceFixture.GraphicsDevice;
            using var texture = SyntheticTextures.SolidTexture(device, 8, 8, Color.White);
            var region = new TextureRegion(texture, new Rectangle(0, 0, 8, 8), new Vector2(4, 4));
            var world = World.Create();
            RenderEntities.AddCamera(world, new RenderSettings(), WorldToNdc);
            var entity = RenderEntities.AddDrawable(world, new Vector3(32, 32, 0));
            entity.Add(
                new Sprite
                {
                    Texture = region,
                    Size = new Vector2(8, 8),
                    Position = new Vector2(10, 0),
                    Billboard = false,
                },
                new Shape
                {
                    Geometry = new Shape.Circle(Vector2.Zero, 8),
                    Fill = Color.Red,
                    Billboard = false,
                }
            );

            // 执行被测功能，绘制一帧并获取像素。
            var pixels = Render(world);

            // 断言圆独占区域 (26, 32)（距中心 6、精灵之外）像素为红色形状。
            PixelCapture.AssertPixel(pixels, Size, 26, 32, Color.Red, FilledTolerance);
            // 断言精灵独占区域 (44, 32)（距中心 12、圆之外）像素为白色精灵。
            PixelCapture.AssertPixel(pixels, Size, 44, 32, Color.White, FilledTolerance);
            // 断言两者之外 (50, 32)（距中心 18）像素为背景色。
            PixelCapture.AssertPixel(pixels, Size, 50, 32, Background, 0);
        });
    }
}
