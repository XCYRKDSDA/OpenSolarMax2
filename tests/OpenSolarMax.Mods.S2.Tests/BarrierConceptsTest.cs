// 屏障概念创建
//
// InfiniteZBarrier 将路径点与闭合标志写入屏障组件，并按固定间距创建分段边精灵；
// BarrierPreview 为每段创建一条连续预览边。两者根据点序列创建节点和边，共用点间距校验与折线段划分规则。
//
// 适用前提：
// - 描述中的 Points 至少包含两个点。
// - Closed 为 true 时，首点在点序列中只出现一次。
// - 节点尺寸、边间距、边尺寸与预览线宽为正值。
// - InfiniteZBarrier 配置提供节点尺寸、边颜色、边间距与边尺寸。
// - BarrierPreview 配置提供节点尺寸、边颜色与预览线宽。
// - 资产管理器返回可区分的纹理区域。
//
// 行为规格：
// - 任意两个点之间的距离小于节点尺寸最大值时，Applier 抛出 ArgumentException，概念创建调用记录为 0 条。
// - 所有点两两之间的距离均不小于节点尺寸最大值时，Applier 接受该路径。
// - Closed 省略时取 false。
// - Applier 按 Points 中的排列顺序创建节点，每个节点位于对应路径点。
// - 开口路径连接相邻点，闭合路径还连接末点与首点，因此段数分别为点数减一和点数。
// - BarrierMembers.Nodes 按 Points 中的排列顺序保存节点实体。
// - BarrierMembers.EdgeParts 按段顺序保存边实体，同一段内按距段起点从近到远排列。
// - 两个数组的内部顺序与实体创建调用顺序无关。
// - 两点闭合路径生成 A → B 与 B → A 两段。
// - InfiniteZBarrier 的节点使用 Textures/SolarMax2.Atlas.json:BarrierNode，尺寸由 node:size:x 与 node:size:y 指定。
// - InfiniteZBarrier 在每段上创建边精灵，位移依次为 edge:space 的正整数倍，且严格小于段长；段端点由节点表示。
// - 边精灵位于段起点加沿段方向的位移处，+X 方向从段起点指向段终点。
// - 边精灵使用 Textures/SolarMax2.Atlas.json:BarrierLine，颜色由 edge:color 指定，尺寸由 edge:size:x 与 edge:size:y 指定，并使用加法混合。
// - BarrierPreview 的节点使用 Textures/SolarMax2.Atlas.json:BarrierShape，尺寸由 node:size:x 与 node:size:y 指定，透明度为 0.4，并使用加法混合。
// - BarrierPreview 为每段创建一条边，位于段中点，+X 方向从段起点指向段终点。
// - 预览边使用 Textures/Pixel.json:AtCenter，颜色由 edge:color 指定，宽度为 edge:preview:width，长度为段长，透明度为 0.4，并使用加法混合。

using System.ComponentModel;
using System.Globalization;
using Arch.Buffer;
using Arch.Core;
using Arch.Core.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Xna.Framework;
using Nine.Assets;
using Nine.Graphics;
using OpenSolarMax.Game.Utils;
using OpenSolarMax.Mods.Common.Components;
using OpenSolarMax.Mods.S2.Components;
using OpenSolarMax.Mods.S2.Concepts;
using OpenSolarMax.Mods.TestFixtures;
using OpenSolarMax.TestFixtures;
using Zio;

namespace OpenSolarMax.Mods.S2.Tests;

public class BarrierConceptsTest
{
    private const float Tolerance = 1e-5f;
    private const string BarrierNodeTextureKey = "Textures/SolarMax2.Atlas.json:BarrierNode";
    private const string BarrierLineTextureKey = "Textures/SolarMax2.Atlas.json:BarrierLine";
    private const string BarrierShapeTextureKey = "Textures/SolarMax2.Atlas.json:BarrierShape";
    private const string BarrierPixelTextureKey = "Textures/Pixel.json:AtCenter";

    private static readonly Vector2 BaselineNodeSize = new(10, 20);
    private static readonly Vector2 BaselineEdgeSize = new(1, 1);
    private const float BaselineEdgeSpace = 5;
    private const string BaselineEdgeColor = "#FFFFFF";
    private const float BaselinePreviewWidth = 3;

    private static readonly BarrierInputs BaselineBarrierInputs = new(
        BaselineNodeSize,
        BaselineEdgeSpace,
        BaselineEdgeSize,
        BaselineEdgeColor,
        BaselinePreviewWidth
    );

    private static readonly PreviewInputs BaselinePreviewInputs = new(
        BaselineNodeSize,
        BaselinePreviewWidth,
        BaselineEdgeColor
    );

    static BarrierConceptsTest()
    {
        // 注册颜色转换器，使配置中的颜色字符串能够绑定为颜色。
        TypeDescriptor.AddAttributes(
            typeof(Color),
            new TypeConverterAttribute(typeof(ColorConverter))
        );
    }

    public sealed record PathSpacingCase(Vector2[] Points, Vector2 NodeSize);

    public sealed record BarrierInputs(
        Vector2 NodeSize,
        float EdgeSpace,
        Vector2 EdgeSize,
        string EdgeColor,
        float PreviewWidth
    );

    public sealed record BarrierCase(
        Vector2[] Points,
        bool? Closed,
        bool ExpectedClosed,
        BarrierInputs Inputs,
        Vector2 ExpectedNodeSize,
        Vector2 ExpectedEdgeSize,
        Color ExpectedEdgeColor,
        Vector2[] ExpectedNodePositions,
        Vector2[] ExpectedEdgePositions,
        Vector3[] ExpectedEdgeDirections
    );

    public sealed record PreviewInputs(Vector2 NodeSize, float PreviewWidth, string EdgeColor);

    public sealed record PreviewCase(
        Vector2[] Points,
        bool? Closed,
        PreviewInputs Inputs,
        Vector2 ExpectedNodeSize,
        Color ExpectedEdgeColor,
        Vector2[] ExpectedNodePositions,
        Vector2[] ExpectedEdgePositions,
        Vector2[] ExpectedEdgeSizes,
        Vector3[] ExpectedEdgeDirections
    );

    public static TheoryData<string, PathSpacingCase> AcceptedPathSpacingCases =>
        new()
        {
            { "接受间距等于节点尺寸的点", new([new(0, 0), new(20, 0)], new(10, 20)) },
            { "接受斜线距离等于节点尺寸的点", new([new(0, 0), new(12, 16)], new(10, 20)) },
        };

    public static TheoryData<string, PathSpacingCase> RejectedPathSpacingCases =>
        new()
        {
            { "拒绝间距小于节点尺寸的点", new([new(0, 0), new(19, 0)], new(10, 20)) },
            {
                "拒绝不相邻但过近的点",
                new([new(0, 0), new(30, 0), new(30, 30), new(0, 19)], new(10, 20))
            },
            { "按节点尺寸最大值拒绝过近点", new([new(0, 0), new(15, 0)], new(20, 10)) },
            { "按欧氏距离拒绝斜线过近点", new([new(0, 0), new(12, 15)], new(10, 20)) },
        };

    public static TheoryData<string, BarrierCase> BarrierCases =>
        new()
        {
            {
                "创建开口两点屏障",
                new(
                    [new(0, 0), new(25, 0)],
                    null,
                    false,
                    BaselineBarrierInputs,
                    new(10, 20),
                    new(1, 1),
                    Color.White,
                    [new(0, 0), new(25, 0)],
                    [new(5, 0), new(10, 0), new(15, 0), new(20, 0)],
                    [new(1, 0, 0), new(1, 0, 0), new(1, 0, 0), new(1, 0, 0)]
                )
            },
            {
                "创建斜线屏障",
                new(
                    [new(0, 0), new(12, 16)],
                    null,
                    false,
                    BaselineBarrierInputs,
                    new(10, 20),
                    new(1, 1),
                    Color.White,
                    [new(0, 0), new(12, 16)],
                    [new(3, 4), new(6, 8), new(9, 12)],
                    [new(0.6f, 0.8f, 0), new(0.6f, 0.8f, 0), new(0.6f, 0.8f, 0)]
                )
            },
            {
                "创建开口折线",
                new(
                    [new(0, 0), new(25, 0), new(25, 20)],
                    null,
                    false,
                    BaselineBarrierInputs,
                    new(10, 20),
                    new(1, 1),
                    Color.White,
                    [new(0, 0), new(25, 0), new(25, 20)],
                    [
                        new(5, 0),
                        new(10, 0),
                        new(15, 0),
                        new(20, 0),
                        new(25, 5),
                        new(25, 10),
                        new(25, 15),
                    ],
                    [
                        new(1, 0, 0),
                        new(1, 0, 0),
                        new(1, 0, 0),
                        new(1, 0, 0),
                        new(0, 1, 0),
                        new(0, 1, 0),
                        new(0, 1, 0),
                    ]
                )
            },
            {
                "创建闭合折线",
                new(
                    [new(0, 0), new(30, 0), new(30, 30), new(0, 30)],
                    true,
                    true,
                    BaselineBarrierInputs,
                    new(10, 20),
                    new(1, 1),
                    Color.White,
                    [new(0, 0), new(30, 0), new(30, 30), new(0, 30)],
                    [
                        new(5, 0),
                        new(10, 0),
                        new(15, 0),
                        new(20, 0),
                        new(25, 0),
                        new(30, 5),
                        new(30, 10),
                        new(30, 15),
                        new(30, 20),
                        new(30, 25),
                        new(25, 30),
                        new(20, 30),
                        new(15, 30),
                        new(10, 30),
                        new(5, 30),
                        new(0, 25),
                        new(0, 20),
                        new(0, 15),
                        new(0, 10),
                        new(0, 5),
                    ],
                    [
                        new(1, 0, 0),
                        new(1, 0, 0),
                        new(1, 0, 0),
                        new(1, 0, 0),
                        new(1, 0, 0),
                        new(0, 1, 0),
                        new(0, 1, 0),
                        new(0, 1, 0),
                        new(0, 1, 0),
                        new(0, 1, 0),
                        new(-1, 0, 0),
                        new(-1, 0, 0),
                        new(-1, 0, 0),
                        new(-1, 0, 0),
                        new(-1, 0, 0),
                        new(0, -1, 0),
                        new(0, -1, 0),
                        new(0, -1, 0),
                        new(0, -1, 0),
                        new(0, -1, 0),
                    ]
                )
            },
            {
                "段长等于边间距时保持边精灵数量为零",
                new(
                    [new(0, 0), new(20, 0)],
                    null,
                    false,
                    BaselineBarrierInputs with
                    {
                        EdgeSpace = 20,
                    },
                    new(10, 20),
                    new(1, 1),
                    Color.White,
                    [new(0, 0), new(20, 0)],
                    [],
                    []
                )
            },
        };

    public static TheoryData<string, BarrierCase> ConfiguredBarrierCases =>
        new()
        {
            {
                "按配置设置屏障节点尺寸、边间距、边尺寸与颜色",
                new(
                    [new(0, 0), new(25, 0)],
                    null,
                    false,
                    new(new(8, 12), 10, new(2, 3), "#112233", 3),
                    new(8, 12),
                    new(2, 3),
                    new Color(17, 34, 51, 255),
                    [new(0, 0), new(25, 0)],
                    [new(10, 0), new(20, 0)],
                    [new(1, 0, 0), new(1, 0, 0)]
                )
            },
        };

    public static TheoryData<string, PreviewCase> PreviewCases =>
        new()
        {
            {
                "创建开口两点预览",
                new(
                    [new(0, 0), new(25, 0)],
                    null,
                    BaselinePreviewInputs,
                    new(10, 20),
                    Color.White,
                    [new(0, 0), new(25, 0)],
                    [new(12.5f, 0)],
                    [new(25, 3)],
                    [new(1, 0, 0)]
                )
            },
            {
                "创建斜线预览",
                new(
                    [new(0, 0), new(12, 16)],
                    null,
                    BaselinePreviewInputs,
                    new(10, 20),
                    Color.White,
                    [new(0, 0), new(12, 16)],
                    [new(6, 8)],
                    [new(20, 3)],
                    [new(0.6f, 0.8f, 0)]
                )
            },
            {
                "创建开口折线预览",
                new(
                    [new(0, 0), new(25, 0), new(25, 20)],
                    null,
                    BaselinePreviewInputs,
                    new(10, 20),
                    Color.White,
                    [new(0, 0), new(25, 0), new(25, 20)],
                    [new(12.5f, 0), new(25, 10)],
                    [new(25, 3), new(20, 3)],
                    [new(1, 0, 0), new(0, 1, 0)]
                )
            },
            {
                "创建闭合折线预览",
                new(
                    [new(0, 0), new(30, 0), new(30, 30), new(0, 30)],
                    true,
                    BaselinePreviewInputs,
                    new(10, 20),
                    Color.White,
                    [new(0, 0), new(30, 0), new(30, 30), new(0, 30)],
                    [new(15, 0), new(30, 15), new(15, 30), new(0, 15)],
                    [new(30, 3), new(30, 3), new(30, 3), new(30, 3)],
                    [new(1, 0, 0), new(0, 1, 0), new(-1, 0, 0), new(0, -1, 0)]
                )
            },
        };

    public static TheoryData<string, PreviewCase> ConfiguredPreviewCases =>
        new()
        {
            {
                "按配置设置预览节点尺寸、线宽与颜色",
                new(
                    [new(0, 0), new(25, 0)],
                    null,
                    new(new(8, 12), 5, "#445566"),
                    new(8, 12),
                    new Color(68, 85, 102, 255),
                    [new(0, 0), new(25, 0)],
                    [new(12.5f, 0)],
                    [new(25, 5)],
                    [new(1, 0, 0)]
                )
            },
        };

    private sealed record TestContext(
        World World,
        Entity Entity,
        RecordingConceptFactory Factory,
        StubAssetsManager Assets,
        CommandBuffer CommandBuffer
    );

    private sealed class StubAssetsManager : IAssetsManager
    {
        private readonly Dictionary<string, TextureRegion> _regions = new()
        {
            [BarrierNodeTextureKey] = new(null!, new Rectangle(0, 0, 1, 1)),
            [BarrierLineTextureKey] = new(null!, new Rectangle(1, 0, 1, 1)),
            [BarrierShapeTextureKey] = new(null!, new Rectangle(2, 0, 1, 1)),
            [BarrierPixelTextureKey] = new(null!, new Rectangle(3, 0, 1, 1)),
        };

        public TextureRegion GetRegion(string key) => _regions[key];

        public T Load<T>(in UPath path, bool cache = true) => (T)(object)_regions[path.ToString()];

        public void Unload<T>(in UPath path) { }

        public void Dispose() { }
    }

    private static IConfiguration BuildConfig(
        Vector2 nodeSize,
        float edgeSpace,
        Vector2 edgeSize,
        string edgeColor,
        float previewWidth
    ) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["applier:barrier:node:size:x"] = nodeSize.X.ToString(
                        CultureInfo.InvariantCulture
                    ),
                    ["applier:barrier:node:size:y"] = nodeSize.Y.ToString(
                        CultureInfo.InvariantCulture
                    ),
                    ["applier:barrier:edge:space"] = edgeSpace.ToString(
                        CultureInfo.InvariantCulture
                    ),
                    ["applier:barrier:edge:size:x"] = edgeSize.X.ToString(
                        CultureInfo.InvariantCulture
                    ),
                    ["applier:barrier:edge:size:y"] = edgeSize.Y.ToString(
                        CultureInfo.InvariantCulture
                    ),
                    ["applier:barrier:edge:color"] = edgeColor,
                    ["applier:barrier:edge:preview:width"] = previewWidth.ToString(
                        CultureInfo.InvariantCulture
                    ),
                }
            )
            .Build()
            .GetSection("applier:barrier");

    private static IConfiguration BuildConfig(BarrierInputs inputs) =>
        BuildConfig(
            inputs.NodeSize,
            inputs.EdgeSpace,
            inputs.EdgeSize,
            inputs.EdgeColor,
            inputs.PreviewWidth
        );

    private static IConfiguration BuildConfig(PreviewInputs inputs) =>
        BuildConfig(
            inputs.NodeSize,
            BaselineEdgeSpace,
            BaselineEdgeSize,
            inputs.EdgeColor,
            inputs.PreviewWidth
        );

    private static TestContext CreateContext(bool preview)
    {
        var world = World.Create();
        var entity = world.Create(
            preview ? BarrierPreviewDefinition.Signature : InfiniteZBarrierDefinition.Signature
        );
        return new(
            world,
            entity,
            new RecordingConceptFactory(),
            new StubAssetsManager(),
            new CommandBuffer()
        );
    }

    private static InfiniteZBarrierDescription CreateBarrierDescription(
        Vector2[] points,
        bool? closed
    )
    {
        var description = new InfiniteZBarrierDescription { Points = points };
        if (closed.HasValue)
            description.Closed = closed.Value;
        return description;
    }

    private static BarrierPreviewDescription CreatePreviewDescription(
        Vector2[] points,
        bool? closed
    )
    {
        var description = new BarrierPreviewDescription { Points = points };
        if (closed.HasValue)
            description.Closed = closed.Value;
        return description;
    }

    private static IReadOnlyDictionary<Entity, DrawableDescription> GetDescriptions(
        RecordingConceptFactory factory
    ) =>
        factory
            .Calls.Where(call => call.Description is DrawableDescription)
            .ToDictionary(call => call.Created, call => (DrawableDescription)call.Description);

    private static (
        InfiniteZBarrier Component,
        BarrierMembers Members,
        IReadOnlyDictionary<Entity, DrawableDescription> Descriptions
    ) ApplyBarrier(
        TestContext context,
        IConfiguration config,
        InfiniteZBarrierDescription description
    )
    {
        var applier = new InfiniteZBarrierApplier(context.Assets, context.Factory, config);
        applier.Apply(context.CommandBuffer, context.Entity, description);
        context.CommandBuffer.Playback(context.World);
        return (
            context.Entity.Get<InfiniteZBarrier>(),
            context.Entity.Get<BarrierMembers>(),
            GetDescriptions(context.Factory)
        );
    }

    private static (
        BarrierMembers Members,
        IReadOnlyDictionary<Entity, DrawableDescription> Descriptions
    ) ApplyPreview(
        TestContext context,
        IConfiguration config,
        BarrierPreviewDescription description
    )
    {
        var applier = new BarrierPreviewApplier(context.Assets, context.Factory, config);
        applier.Apply(context.CommandBuffer, context.Entity, description);
        context.CommandBuffer.Playback(context.World);
        return (context.Entity.Get<BarrierMembers>(), GetDescriptions(context.Factory));
    }

    private static AbsoluteTransformOptions GetTransform(DrawableDescription description) =>
        description.Transform.AsT0;

    private static void AssertNodePositions(
        BarrierMembers members,
        IReadOnlyDictionary<Entity, DrawableDescription> descriptions,
        Vector2[] expectedPositions
    )
    {
        Assert.Equal(expectedPositions.Length, members.Nodes.Length);
        for (var i = 0; i < expectedPositions.Length; i++)
        {
            var expected = new Vector3(expectedPositions[i], 0);
            MathAssert.Equal(
                expected,
                GetTransform(descriptions[members.Nodes[i]]).Translation,
                Tolerance
            );
        }
    }

    private static void AssertNodeCreationOrder(
        RecordingConceptFactory factory,
        string textureKey,
        TextureRegion textureRegion,
        Vector2[] expectedPositions
    )
    {
        var createdNodes = factory
            .Calls.Where(call =>
                call.Description is DrawableDescription description
                && HasTexture(description, textureKey, textureRegion)
            )
            .Select(call => (DrawableDescription)call.Description)
            .ToArray();
        Assert.Equal(expectedPositions.Length, createdNodes.Length);
        for (var i = 0; i < expectedPositions.Length; i++)
        {
            var expected = new Vector3(expectedPositions[i], 0);
            MathAssert.Equal(expected, GetTransform(createdNodes[i]).Translation, Tolerance);
        }
    }

    private static void AssertEdgeGeometry(
        BarrierMembers members,
        IReadOnlyDictionary<Entity, DrawableDescription> descriptions,
        Vector2[] expectedPositions,
        Vector3[] expectedDirections
    )
    {
        Assert.Equal(expectedPositions.Length, members.EdgeParts.Length);
        Assert.Equal(expectedDirections.Length, members.EdgeParts.Length);
        for (var i = 0; i < expectedPositions.Length; i++)
        {
            var description = descriptions[members.EdgeParts[i]];
            var transform = GetTransform(description);
            var expectedPosition = new Vector3(expectedPositions[i], 0);
            MathAssert.Equal(expectedPosition, transform.Translation, Tolerance);

            var direction = Vector3.Transform(
                Vector3.UnitX,
                Matrix.CreateFromQuaternion(transform.Rotation)
            );
            direction.Normalize();
            MathAssert.Equal(expectedDirections[i], direction, Tolerance);
        }
    }

    private static bool HasTexture(
        DrawableDescription description,
        string key,
        TextureRegion region
    ) => description.Texture.Match(path => path == key, actual => ReferenceEquals(actual, region));

    private static void AssertTexture(
        DrawableDescription description,
        string key,
        TextureRegion region
    ) => Assert.True(HasTexture(description, key, region));

    private static void AssertTextureCallCount(
        RecordingConceptFactory factory,
        string key,
        TextureRegion region,
        int expectedCount
    ) =>
        Assert.Equal(
            expectedCount,
            factory.Calls.Count(call =>
                call.Description is DrawableDescription description
                && HasTexture(description, key, region)
            )
        );

    private static void AssertBarrierNodes(
        TestContext context,
        BarrierMembers members,
        IReadOnlyDictionary<Entity, DrawableDescription> descriptions,
        Vector2[] expectedPositions,
        Vector2 expectedSize
    )
    {
        AssertNodePositions(members, descriptions, expectedPositions);
        AssertNodeCreationOrder(
            context.Factory,
            BarrierNodeTextureKey,
            context.Assets.GetRegion(BarrierNodeTextureKey),
            expectedPositions
        );
        foreach (var node in members.Nodes)
        {
            var description = descriptions[node];
            AssertTexture(
                description,
                BarrierNodeTextureKey,
                context.Assets.GetRegion(BarrierNodeTextureKey)
            );
            Assert.Equal(expectedSize, description.Size);
        }
    }

    private static void AssertBarrierEdges(
        TestContext context,
        BarrierMembers members,
        IReadOnlyDictionary<Entity, DrawableDescription> descriptions,
        Vector2[] expectedPositions,
        Vector3[] expectedDirections,
        Vector2 expectedSize,
        Color expectedColor
    )
    {
        AssertEdgeGeometry(members, descriptions, expectedPositions, expectedDirections);
        AssertTextureCallCount(
            context.Factory,
            BarrierLineTextureKey,
            context.Assets.GetRegion(BarrierLineTextureKey),
            expectedPositions.Length
        );
        foreach (var edge in members.EdgeParts)
        {
            var description = descriptions[edge];
            AssertTexture(
                description,
                BarrierLineTextureKey,
                context.Assets.GetRegion(BarrierLineTextureKey)
            );
            Assert.Equal(expectedSize, description.Size);
            Assert.Equal(expectedColor, description.Color);
            Assert.Equal(SpriteBlend.Additive, description.Blend);
        }
    }

    private static void AssertPreviewNodes(
        TestContext context,
        BarrierMembers members,
        IReadOnlyDictionary<Entity, DrawableDescription> descriptions,
        Vector2[] expectedPositions,
        Vector2 expectedSize
    )
    {
        AssertNodePositions(members, descriptions, expectedPositions);
        AssertNodeCreationOrder(
            context.Factory,
            BarrierShapeTextureKey,
            context.Assets.GetRegion(BarrierShapeTextureKey),
            expectedPositions
        );
        foreach (var node in members.Nodes)
        {
            var description = descriptions[node];
            AssertTexture(
                description,
                BarrierShapeTextureKey,
                context.Assets.GetRegion(BarrierShapeTextureKey)
            );
            Assert.Equal(expectedSize, description.Size);
            Assert.Equal(0.4f, description.Alpha);
            Assert.Equal(SpriteBlend.Additive, description.Blend);
        }
    }

    private static void AssertPreviewEdges(
        TestContext context,
        BarrierMembers members,
        IReadOnlyDictionary<Entity, DrawableDescription> descriptions,
        Vector2[] expectedPositions,
        Vector2[] expectedSizes,
        Vector3[] expectedDirections,
        Color expectedColor
    )
    {
        AssertEdgeGeometry(members, descriptions, expectedPositions, expectedDirections);
        AssertTextureCallCount(
            context.Factory,
            BarrierPixelTextureKey,
            context.Assets.GetRegion(BarrierPixelTextureKey),
            expectedPositions.Length
        );
        Assert.Equal(expectedSizes.Length, members.EdgeParts.Length);
        for (var i = 0; i < expectedSizes.Length; i++)
        {
            var description = descriptions[members.EdgeParts[i]];
            AssertTexture(
                description,
                BarrierPixelTextureKey,
                context.Assets.GetRegion(BarrierPixelTextureKey)
            );
            Assert.Equal(expectedSizes[i].X, description.Size.X, Tolerance);
            Assert.Equal(expectedSizes[i].Y, description.Size.Y);
            Assert.Equal(expectedColor, description.Color);
            Assert.Equal(0.4f, description.Alpha);
            Assert.Equal(SpriteBlend.Additive, description.Blend);
        }
    }

    [Theory]
    [MemberData(nameof(AcceptedPathSpacingCases))]
    public void 接受满足节点尺寸间距的路径(string _, PathSpacingCase data)
    {
        // 数据准备阶段，为屏障与预览创建世界、父实体、工厂替身、资源替身和用例给定的节点尺寸配置。
        var barrierContext = CreateContext(preview: false);
        var previewContext = CreateContext(preview: true);
        var config = BuildConfig(
            data.NodeSize,
            BaselineEdgeSpace,
            BaselineEdgeSize,
            BaselineEdgeColor,
            BaselinePreviewWidth
        );
        var barrierDescription = CreateBarrierDescription(data.Points, null);
        var previewDescription = CreatePreviewDescription(data.Points, null);

        // 执行被测功能，使用给定路径创建屏障与预览，并回放命令缓冲。
        var barrier = ApplyBarrier(barrierContext, config, barrierDescription);
        var preview = ApplyPreview(previewContext, config, previewDescription);

        // 断言屏障节点按路径点顺序创建并保存。
        AssertNodePositions(barrier.Members, barrier.Descriptions, data.Points);
        AssertNodeCreationOrder(
            barrierContext.Factory,
            BarrierNodeTextureKey,
            barrierContext.Assets.GetRegion(BarrierNodeTextureKey),
            data.Points
        );
        // 断言预览节点按路径点顺序创建并保存。
        AssertNodePositions(preview.Members, preview.Descriptions, data.Points);
        AssertNodeCreationOrder(
            previewContext.Factory,
            BarrierShapeTextureKey,
            previewContext.Assets.GetRegion(BarrierShapeTextureKey),
            data.Points
        );
    }

    [Theory]
    [MemberData(nameof(RejectedPathSpacingCases))]
    public void 拒绝点间距小于节点尺寸最大值的路径(string _, PathSpacingCase data)
    {
        // 数据准备阶段，为屏障与预览创建世界、父实体、工厂替身、资源替身和用例给定的节点尺寸配置。
        var barrierContext = CreateContext(preview: false);
        var previewContext = CreateContext(preview: true);
        var config = BuildConfig(
            data.NodeSize,
            BaselineEdgeSpace,
            BaselineEdgeSize,
            BaselineEdgeColor,
            BaselinePreviewWidth
        );
        var barrierDescription = CreateBarrierDescription(data.Points, null);
        var previewDescription = CreatePreviewDescription(data.Points, null);
        var barrierApplier = new InfiniteZBarrierApplier(
            barrierContext.Assets,
            barrierContext.Factory,
            config
        );
        var previewApplier = new BarrierPreviewApplier(
            previewContext.Assets,
            previewContext.Factory,
            config
        );

        // 执行被测功能，使用给定路径调用屏障与预览应用器，并捕获异常。
        var barrierException = Record.Exception(() =>
            barrierApplier.Apply(
                barrierContext.CommandBuffer,
                barrierContext.Entity,
                barrierDescription
            )
        );
        var previewException = Record.Exception(() =>
            previewApplier.Apply(
                previewContext.CommandBuffer,
                previewContext.Entity,
                previewDescription
            )
        );

        // 断言屏障拒绝该路径并抛出 ArgumentException。
        Assert.IsType<ArgumentException>(barrierException);
        // 断言屏障拒绝路径时概念创建调用记录为空。
        Assert.Empty(barrierContext.Factory.Calls);
        // 断言预览拒绝该路径并抛出 ArgumentException。
        Assert.IsType<ArgumentException>(previewException);
        // 断言预览拒绝路径时概念创建调用记录为空。
        Assert.Empty(previewContext.Factory.Calls);
    }

    [Fact]
    public void 为两点闭合路径创建往返段()
    {
        // 数据准备阶段，准备包含两个路径点的闭合路径，并为屏障与预览创建完整测试上下文。
        Vector2[] points = [new(0, 0), new(30, 0)];
        Vector2[] expectedNodePositions = [new(0, 0), new(30, 0)];
        Vector2[] barrierEdgePositions =
        [
            new(5, 0),
            new(10, 0),
            new(15, 0),
            new(20, 0),
            new(25, 0),
            new(25, 0),
            new(20, 0),
            new(15, 0),
            new(10, 0),
            new(5, 0),
        ];
        Vector3[] barrierEdgeDirections =
        [
            new(1, 0, 0),
            new(1, 0, 0),
            new(1, 0, 0),
            new(1, 0, 0),
            new(1, 0, 0),
            new(-1, 0, 0),
            new(-1, 0, 0),
            new(-1, 0, 0),
            new(-1, 0, 0),
            new(-1, 0, 0),
        ];
        Vector2[] previewEdgePositions = [new(15, 0), new(15, 0)];
        Vector2[] previewEdgeSizes = [new(30, 3), new(30, 3)];
        Vector3[] previewEdgeDirections = [new(1, 0, 0), new(-1, 0, 0)];
        var barrierContext = CreateContext(preview: false);
        var previewContext = CreateContext(preview: true);
        var barrierConfig = BuildConfig(BaselineBarrierInputs);
        var previewConfig = BuildConfig(BaselinePreviewInputs);

        // 执行被测功能，使用两点闭合路径创建屏障与预览，并回放命令缓冲。
        var barrier = ApplyBarrier(
            barrierContext,
            barrierConfig,
            CreateBarrierDescription(points, true)
        );
        var preview = ApplyPreview(
            previewContext,
            previewConfig,
            CreatePreviewDescription(points, true)
        );

        // 断言屏障组件保存给定点序列和闭合标志。
        Assert.Equal(points, barrier.Component.Points);
        Assert.True(barrier.Component.Closed);
        // 断言屏障节点按路径点顺序创建并保存。
        AssertBarrierNodes(
            barrierContext,
            barrier.Members,
            barrier.Descriptions,
            expectedNodePositions,
            new(10, 20)
        );
        // 断言屏障边精灵按往返段顺序保存到 EdgeParts。
        AssertBarrierEdges(
            barrierContext,
            barrier.Members,
            barrier.Descriptions,
            barrierEdgePositions,
            barrierEdgeDirections,
            new(1, 1),
            Color.White
        );
        // 断言预览节点按路径点顺序创建并保存。
        AssertPreviewNodes(
            previewContext,
            preview.Members,
            preview.Descriptions,
            expectedNodePositions,
            new(10, 20)
        );
        // 断言预览边按往返段顺序保存到 EdgeParts。
        AssertPreviewEdges(
            previewContext,
            preview.Members,
            preview.Descriptions,
            previewEdgePositions,
            previewEdgeSizes,
            previewEdgeDirections,
            Color.White
        );
    }

    [Theory]
    [MemberData(nameof(BarrierCases))]
    public void 创建屏障节点和边精灵(string _, BarrierCase data)
    {
        // 数据准备阶段，创建屏障测试上下文，并按用例给定路径、闭合标志和配置准备描述。
        var context = CreateContext(preview: false);
        var config = BuildConfig(data.Inputs);
        var description = CreateBarrierDescription(data.Points, data.Closed);

        // 执行被测功能，创建屏障节点和边精灵，并回放命令缓冲。
        var result = ApplyBarrier(context, config, description);

        // 断言屏障组件保存用例给定的点序列和闭合标志。
        Assert.Equal(data.Points, result.Component.Points);
        Assert.Equal(data.ExpectedClosed, result.Component.Closed);
        // 断言屏障节点按路径点顺序创建并保存，并应用节点纹理与尺寸。
        AssertBarrierNodes(
            context,
            result.Members,
            result.Descriptions,
            data.ExpectedNodePositions,
            data.ExpectedNodeSize
        );
        // 断言屏障边精灵按段顺序保存到 EdgeParts，并应用纹理、尺寸、颜色与混合模式。
        AssertBarrierEdges(
            context,
            result.Members,
            result.Descriptions,
            data.ExpectedEdgePositions,
            data.ExpectedEdgeDirections,
            data.ExpectedEdgeSize,
            data.ExpectedEdgeColor
        );
    }

    [Theory]
    [MemberData(nameof(ConfiguredBarrierCases))]
    public void 按配置设置屏障节点与边外观(string _, BarrierCase data)
    {
        // 数据准备阶段，创建屏障测试上下文，并按用例给定配置准备节点尺寸、边间距、边尺寸与颜色。
        var context = CreateContext(preview: false);
        var config = BuildConfig(data.Inputs);
        var description = CreateBarrierDescription(data.Points, data.Closed);

        // 执行被测功能，按用例配置创建屏障节点和边精灵，并回放命令缓冲。
        var result = ApplyBarrier(context, config, description);

        // 断言屏障节点按路径点顺序创建并保存，并应用配置中的节点尺寸。
        AssertBarrierNodes(
            context,
            result.Members,
            result.Descriptions,
            data.ExpectedNodePositions,
            data.ExpectedNodeSize
        );
        // 断言屏障边精灵按配置间距保存到 EdgeParts，并应用配置中的边尺寸与颜色。
        AssertBarrierEdges(
            context,
            result.Members,
            result.Descriptions,
            data.ExpectedEdgePositions,
            data.ExpectedEdgeDirections,
            data.ExpectedEdgeSize,
            data.ExpectedEdgeColor
        );
    }

    [Theory]
    [MemberData(nameof(PreviewCases))]
    public void 创建预览节点和边(string _, PreviewCase data)
    {
        // 数据准备阶段，创建预览测试上下文，并按用例给定路径、闭合标志和配置准备描述。
        var context = CreateContext(preview: true);
        var config = BuildConfig(data.Inputs);
        var description = CreatePreviewDescription(data.Points, data.Closed);

        // 执行被测功能，创建预览节点和连续边，并回放命令缓冲。
        var result = ApplyPreview(context, config, description);

        // 断言预览节点按路径点顺序创建并保存，并应用节点纹理、尺寸、透明度与混合模式。
        AssertPreviewNodes(
            context,
            result.Members,
            result.Descriptions,
            data.ExpectedNodePositions,
            data.ExpectedNodeSize
        );
        // 断言预览边按段顺序保存到 EdgeParts，并应用纹理、尺寸、颜色、透明度与混合模式。
        AssertPreviewEdges(
            context,
            result.Members,
            result.Descriptions,
            data.ExpectedEdgePositions,
            data.ExpectedEdgeSizes,
            data.ExpectedEdgeDirections,
            data.ExpectedEdgeColor
        );
    }

    [Theory]
    [MemberData(nameof(ConfiguredPreviewCases))]
    public void 按配置设置预览节点与边外观(string _, PreviewCase data)
    {
        // 数据准备阶段，创建预览测试上下文，并按用例给定配置准备节点尺寸、预览线宽与颜色。
        var context = CreateContext(preview: true);
        var config = BuildConfig(data.Inputs);
        var description = CreatePreviewDescription(data.Points, data.Closed);

        // 执行被测功能，按用例配置创建预览节点和连续边，并回放命令缓冲。
        var result = ApplyPreview(context, config, description);

        // 断言预览节点按路径点顺序创建并保存，并应用配置中的节点尺寸。
        AssertPreviewNodes(
            context,
            result.Members,
            result.Descriptions,
            data.ExpectedNodePositions,
            data.ExpectedNodeSize
        );
        // 断言预览边按配置线宽保存到 EdgeParts，并应用配置中的颜色。
        AssertPreviewEdges(
            context,
            result.Members,
            result.Descriptions,
            data.ExpectedEdgePositions,
            data.ExpectedEdgeSizes,
            data.ExpectedEdgeDirections,
            data.ExpectedEdgeColor
        );
    }
}
