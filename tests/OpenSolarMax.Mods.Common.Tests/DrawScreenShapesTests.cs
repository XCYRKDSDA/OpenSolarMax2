// 屏幕形状绘制
//
// DrawScreenShapesSystem 把携带形状与屏幕变换的实体绘制到相机。它先按屏幕变换的 Z
// 升序（Z 相同按实体 Id 升序）排序实体，再对每个相机以屏幕到 NDC 的投影开启批处理，
// 逐个把形状按屏幕位姿摆放并绘制。
//
// - 绘制参与者是同时具备 Shape 与 ScreenTransform 组件的实体。
// - 绘制由具备 Projection 组件的相机实体驱动，屏幕坐标到渲染目标的映射由该相机的 ScreenToNdc 决定。
// - 系统按屏幕位姿摆放形状：Position 是原点屏幕坐标，几何坐标是相对原点的偏移，Rotation 以弧度围绕原点旋转，Scale 同时缩放几何尺寸与描边厚度。
// - Shape 的全部几何类型（圆形、圆弧、线段、椭圆、矩形、文本）都参与绘制。
// - 实体按 ScreenTransform.Z 升序绘制，Z 相同按实体 Id 升序，后绘制者在重叠处覆盖先绘制者。
// - 填充颜色来自 Shape.Fill，描边颜色来自 Shape.Border，整体不透明度来自 Shape.Alpha，以 Alpha 混合叠加到画面。
// - 形状描边支持虚线样式，虚线段数沿周长固定，实线占比可调。

using Apos.Shapes;
using Arch.Core;
using Arch.Core.Extensions;
using Microsoft.Xna.Framework;
using OpenSolarMax.Game.TestFixtures;
using OpenSolarMax.Mods.Common.Components;
using OpenSolarMax.Mods.Common.Systems;
using OpenSolarMax.TestFixtures;

namespace OpenSolarMax.Mods.Common.Tests;

public class DrawScreenShapesTests
{
    // 渲染目标与正交投影同尺寸，使屏幕坐标与像素一比一。
    private const int Size = 64;
    private static readonly Color Background = new(32, 32, 32);

    // 实心像素可能读 254 而非 255，留裕量；背景探针用容差 0。
    private const int FilledTolerance = 4;

    private readonly GraphicsDeviceFixture _deviceFixture;
    private readonly ShapeBatch _batch;
    private readonly GoldenReference _golden;

    public DrawScreenShapesTests(GraphicsDeviceFixture deviceFixture)
    {
        _deviceFixture = deviceFixture;
        // 设备线程构造一次复用，系统每次 Update 自行 Begin/End。
        _batch = deviceFixture.Run(() => new ShapeBatch(deviceFixture.GraphicsDevice));
        _golden = new GoldenReference(
            deviceFixture.GraphicsDevice,
            Size,
            ReferenceDirectory,
            SourceReferenceDirectory
        );
    }

    // 屏幕到 NDC 的正交投影把屏幕 (x, y) 映射到像素 (x, y)，原点在左上、Y 向下、一比一。
    // 该方向与真实游戏屏幕投影一致，匹配批处理默认的剔除状态。
    private static Matrix ScreenToNdc =>
        Matrix.CreateOrthographicOffCenter(0, Size, Size, 0, 0, -1);

    private static string ReferenceDirectory =>
        Path.Combine(AppContext.BaseDirectory, "TestData", nameof(DrawScreenShapesTests));

    private static string SourceReferenceDirectory
    {
        get
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (
                dir is not null
                && !File.Exists(Path.Combine(dir.FullName, "OpenSolarMax.Mods.Common.Tests.csproj"))
            )
            {
                dir = dir.Parent;
            }
            Assert.NotNull(dir);
            var path = Path.Combine(dir.FullName, "TestData", nameof(DrawScreenShapesTests));
            Directory.CreateDirectory(path);
            return path;
        }
    }

    private Color[] Render(World world) =>
        PixelCapture.Capture(
            _deviceFixture.GraphicsDevice,
            Size,
            Background,
            () => new DrawScreenShapesSystem(world, _batch).Update()
        );

    // TODO: 支持形状选择绘制到哪个相机。当前每个相机绘制全部参与形状。
    // 创建一个相机实体，携带指定的屏幕到 NDC 投影。
    private static void AddCamera(World world, Matrix screenToNdc)
    {
        var camera = world.Create();
        camera.Add(new Projection { ScreenToNdc = screenToNdc });
    }

    // 创建一个实体，携带屏幕变换与形状组件。
    private static void AddShape(World world, ScreenTransform transform, Shape shape)
    {
        var entity = world.Create();
        entity.Add(transform);
        entity.Add(shape);
    }

    // 构造指定半径与填充色的实心圆形状。
    private static Shape SolidCircle(float radius, Color fill) =>
        new() { Geometry = new Shape.Circle(Vector2.Zero, radius), Fill = fill };

    // 屏幕坐标 Y 向下，探针断言按 Y 向上读取像素，这里把屏幕 Y 换算为探针 Y。
    private static void AssertScreenPixel(
        Color[] pixels,
        int screenX,
        int screenY,
        Color expected,
        int tolerance
    ) => PixelCapture.AssertPixel(pixels, Size, screenX, Size - screenY, expected, tolerance);

    public sealed record ScreenShapeCase(ScreenTransform Transform, Shape Shape);

    public static TheoryData<string, ScreenShapeCase> ScreenShapeGoldenCases =>
        new()
        {
            {
                "按屏幕坐标与局部偏移放置形状",
                new ScreenShapeCase(
                    new ScreenTransform { Position = new Vector2(40, 24) },
                    new Shape
                    {
                        Geometry = new Shape.Circle(new Vector2(8, 0), 6),
                        Fill = Color.White,
                    }
                )
            },
            {
                "围绕原点旋转形状",
                new ScreenShapeCase(
                    new ScreenTransform { Position = new Vector2(32, 32), Rotation = MathF.PI / 4 },
                    new Shape
                    {
                        Geometry = new Shape.Ellipse(new Vector2(12, 0), 8, 3),
                        Fill = Color.White,
                    }
                )
            },
            {
                "按缩放调整几何与描边尺寸",
                new ScreenShapeCase(
                    new ScreenTransform { Position = new Vector2(32, 32) },
                    new Shape
                    {
                        Geometry = new Shape.Circle(Vector2.Zero, 8),
                        Fill = Color.Transparent,
                        Border = Color.White,
                        BorderThickness = 4,
                        BorderAlignment = Shape.ThicknessAlignment.Centered,
                        Scale = 2,
                    }
                )
            },
            {
                "绘制圆弧",
                new ScreenShapeCase(
                    new ScreenTransform { Position = new Vector2(32, 32) },
                    new Shape
                    {
                        Geometry = new Shape.Arc(Vector2.Zero, 10, 0, MathF.PI / 2),
                        Fill = Color.Transparent,
                        Border = Color.White,
                        BorderThickness = 2,
                    }
                )
            },
            {
                "绘制线段",
                new ScreenShapeCase(
                    new ScreenTransform { Position = new Vector2(32, 32) },
                    new Shape
                    {
                        Geometry = new Shape.Line(-10, 10),
                        Fill = Color.Transparent,
                        Border = Color.White,
                        BorderThickness = 2,
                    }
                )
            },
            {
                "绘制矩形",
                new ScreenShapeCase(
                    new ScreenTransform { Position = new Vector2(32, 32) },
                    new Shape
                    {
                        Geometry = new Shape.Rectangle(new Vector2(-8, -8), new Vector2(16, 16)),
                        Fill = Color.Transparent,
                        Border = Color.White,
                        BorderThickness = 2,
                    }
                )
            },
            {
                "绘制虚线圆环",
                new ScreenShapeCase(
                    new ScreenTransform { Position = new Vector2(32, 32) },
                    new Shape
                    {
                        Geometry = new Shape.Circle(Vector2.Zero, 10),
                        Fill = Color.Transparent,
                        Border = Color.White,
                        BorderThickness = 2,
                        Dash = DashStyle.FromCount(8, 0.5f),
                    }
                )
            },
            {
                "绘制虚线圆弧",
                new ScreenShapeCase(
                    new ScreenTransform { Position = new Vector2(32, 32) },
                    new Shape
                    {
                        Geometry = new Shape.Arc(Vector2.Zero, 10, 0, MathF.PI / 2),
                        Fill = Color.Transparent,
                        Border = Color.White,
                        BorderThickness = 2,
                        Dash = DashStyle.FromCount(3, 0.5f),
                    }
                )
            },
            {
                "绘制虚线线段",
                new ScreenShapeCase(
                    new ScreenTransform { Position = new Vector2(32, 32) },
                    new Shape
                    {
                        Geometry = new Shape.Line(-10, 10),
                        Fill = Color.Transparent,
                        Border = Color.White,
                        BorderThickness = 2,
                        Dash = DashStyle.FromCount(4, 0.5f),
                    }
                )
            },
            {
                "绘制虚线椭圆",
                new ScreenShapeCase(
                    new ScreenTransform { Position = new Vector2(32, 32) },
                    new Shape
                    {
                        Geometry = new Shape.Ellipse(Vector2.Zero, 12, 6),
                        Fill = Color.Transparent,
                        Border = Color.White,
                        BorderThickness = 2,
                        Dash = DashStyle.FromCount(8, 0.5f),
                    }
                )
            },
            {
                "绘制虚线矩形",
                new ScreenShapeCase(
                    new ScreenTransform { Position = new Vector2(32, 32) },
                    new Shape
                    {
                        Geometry = new Shape.Rectangle(new Vector2(-8, -8), new Vector2(16, 16)),
                        Fill = Color.Transparent,
                        Border = Color.White,
                        BorderThickness = 2,
                        Dash = DashStyle.FromCount(8, 0.5f),
                    }
                )
            },
            {
                "绘制段数加倍的虚线圆环",
                new ScreenShapeCase(
                    new ScreenTransform { Position = new Vector2(32, 32) },
                    new Shape
                    {
                        Geometry = new Shape.Circle(Vector2.Zero, 10),
                        Fill = Color.Transparent,
                        Border = Color.White,
                        BorderThickness = 2,
                        Dash = DashStyle.FromCount(16, 0.5f),
                    }
                )
            },
            {
                "绘制实线占四分之一的虚线圆环",
                new ScreenShapeCase(
                    new ScreenTransform { Position = new Vector2(32, 32) },
                    new Shape
                    {
                        Geometry = new Shape.Circle(Vector2.Zero, 10),
                        Fill = Color.Transparent,
                        Border = Color.White,
                        BorderThickness = 2,
                        Dash = DashStyle.FromCount(8, 0.25f),
                    }
                )
            },
            {
                "绘制实线占四分之三的虚线圆环",
                new ScreenShapeCase(
                    new ScreenTransform { Position = new Vector2(32, 32) },
                    new Shape
                    {
                        Geometry = new Shape.Circle(Vector2.Zero, 10),
                        Fill = Color.Transparent,
                        Border = Color.White,
                        BorderThickness = 2,
                        Dash = DashStyle.FromCount(8, 0.75f),
                    }
                )
            },
        };

    [Theory]
    [MemberData(nameof(ScreenShapeGoldenCases))]
    public void 匹配屏幕形状渲染图像(string caseName, ScreenShapeCase data)
    {
        _deviceFixture.Run(() =>
        {
            // 数据准备阶段，相机采用屏幕投影，实体携带用例给定的屏幕变换与形状组件。
            var world = World.Create();
            AddCamera(world, ScreenToNdc);
            AddShape(world, data.Transform, data.Shape);

            // 执行被测功能，绘制一帧并获取像素。
            var pixels = Render(world);

            // 断言整幅像素与人工审核的黄金参考图一致。
            _golden.CompareOrGenerate(pixels, caseName);
        });
    }

    [Fact]
    public void 匹配屏幕文本渲染图像()
    {
        _deviceFixture.Run(() =>
        {
            // 数据准备阶段，白色文本「SolarMax」，字号 10，左上对齐，屏幕原点 (4, 24) 使整串字形落在画面内。
            var fontBytes = File.ReadAllBytes(
                Path.Combine(
                    AppContext.BaseDirectory,
                    "TestData",
                    nameof(DrawScreenShapesTests),
                    "Downlink.ttf"
                )
            );
            var font = new ShapeFont(fontBytes);
            var world = World.Create();
            AddCamera(world, ScreenToNdc);
            AddShape(
                world,
                new ScreenTransform { Position = new Vector2(4, 24) },
                new Shape
                {
                    Geometry = new Shape.Text(Vector2.Zero, "SolarMax", 10, font),
                    Fill = Color.White,
                }
            );

            // 执行被测功能，绘制一帧并获取像素。
            var pixels = Render(world);

            // 断言整幅像素与人工审核的黄金参考图一致。
            _golden.CompareOrGenerate(pixels, nameof(匹配屏幕文本渲染图像));
        });
    }

    public sealed record LayerCase(float RedZ, float BlueZ, bool RedFirst, Color Expected);

    public static TheoryData<string, LayerCase> LayerCases =>
        new()
        {
            { "Z较大的蓝圆覆盖红圆", new LayerCase(0, 1, true, Color.Blue) },
            { "Z较大的红圆覆盖蓝圆", new LayerCase(1, 0, true, Color.Red) },
            { "Z相同时Id较大的蓝圆覆盖红圆", new LayerCase(0, 0, true, Color.Blue) },
            { "Z相同时Id较大的红圆覆盖蓝圆", new LayerCase(0, 0, false, Color.Red) },
        };

    [Theory]
    [MemberData(nameof(LayerCases))]
    public void 按绘制顺序覆盖形状(string caseName, LayerCase data)
    {
        _deviceFixture.Run(() =>
        {
            // 数据准备阶段，两个同位 (32,32) 半径 8 的实心圆红蓝各一，按用例给定 Z 与创建顺序摆放。
            var world = World.Create();
            AddCamera(world, ScreenToNdc);
            var redTransform = new ScreenTransform
            {
                Position = new Vector2(32, 32),
                Z = data.RedZ,
            };
            var blueTransform = new ScreenTransform
            {
                Position = new Vector2(32, 32),
                Z = data.BlueZ,
            };
            if (data.RedFirst)
            {
                AddShape(world, redTransform, SolidCircle(8, Color.Red));
                AddShape(world, blueTransform, SolidCircle(8, Color.Blue));
            }
            else
            {
                AddShape(world, blueTransform, SolidCircle(8, Color.Blue));
                AddShape(world, redTransform, SolidCircle(8, Color.Red));
            }

            // 执行被测功能，绘制一帧并获取像素。
            var pixels = Render(world);

            // 断言重叠中心像素为后绘制者的颜色。
            AssertScreenPixel(pixels, 32, 32, data.Expected, FilledTolerance);
        });
    }

    public sealed record SelectionCase(bool HasShape, bool HasTransform);

    public static TheoryData<string, SelectionCase> SelectionCases =>
        new()
        {
            { "排除只携带Shape的实体", new SelectionCase(true, false) },
            { "排除只携带ScreenTransform的实体", new SelectionCase(false, true) },
        };

    [Theory]
    [MemberData(nameof(SelectionCases))]
    public void 筛选绘制参与实体(string caseName, SelectionCase data)
    {
        _deviceFixture.Run(() =>
        {
            // 数据准备阶段，相机与一个位于 (32,32) 的实体，实体按用例只携带 Shape 与 ScreenTransform 之一。
            var world = World.Create();
            AddCamera(world, ScreenToNdc);
            var entity = world.Create();
            if (data.HasShape)
            {
                entity.Add(SolidCircle(8, Color.Red));
            }
            if (data.HasTransform)
            {
                entity.Add(new ScreenTransform { Position = new Vector2(32, 32) });
            }

            // 执行被测功能，绘制一帧并获取像素。
            var pixels = Render(world);

            // 断言中心像素保持背景色。
            AssertScreenPixel(pixels, 32, 32, Background, 0);
        });
    }

    [Fact]
    public void 按透明度混合形状()
    {
        _deviceFixture.Run(() =>
        {
            // 数据准备阶段，红色半径 8 实心圆位于 (32,32)，透明度 0.5。
            var world = World.Create();
            AddCamera(world, ScreenToNdc);
            var shape = SolidCircle(8, Color.Red);
            shape.Alpha = 0.5f;
            AddShape(world, new ScreenTransform { Position = new Vector2(32, 32) }, shape);

            // 执行被测功能，绘制一帧并获取像素。
            var pixels = Render(world);

            // 断言中心像素等于按标准 Alpha 混合公式独立推导的期望颜色。
            // 期望 R = 255×0.5 + 32×0.5 = 143.5 取整 143，G 与 B = 0×0.5 + 32×0.5 = 16；
            // 容差吸收量化与定点混合舍入。
            AssertScreenPixel(pixels, 32, 32, new Color(143, 16, 16), FilledTolerance);
        });
    }
}
