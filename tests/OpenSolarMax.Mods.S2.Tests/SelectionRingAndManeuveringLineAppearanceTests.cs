// 选中圈、候选圈与操纵线外观计算
//
// CalculateSelectionRingsAndManeuveringLinesAppearanceSystem 根据配置指定的基准倍数、
// 圆圈偏移、线段偏移、厚度与透明度，以及视图的 RenderSettings.UiDrawScale，
// 计算选中圈、候选圈和拖拽线段的屏幕几何与样式。
//
// 适用前提：
// - 天体具有 ReferenceSize，视图具有 Projection 与 RenderSettings。
// - 选中圈、候选圈和线段具有对应的关系索引。
// - 线段目标具有 AbsoluteTransform。
//
// 行为规格：
// - 选中圈与候选圈的几何半径 Shape.Circle.Radius 等于 ReferenceSize.Radius 乘以配置基准倍数再乘投影缩放，且不包含描边偏移。
// - 选中圈与候选圈分别写入配置偏移、厚度与透明度，并使用向内描边。
// - 操纵线起点和天体终点等于基准半径加配置线段偏移与 RenderSettings.UiDrawScale 的乘积。
// - 操纵线目标为光标时终点直接到光标位置。
// - 操纵线应用配置线宽与透明度。

using System.ComponentModel;
using System.Globalization;
using Arch.Core;
using Arch.Core.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Xna.Framework;
using OpenSolarMax.Game.Modding.UI;
using OpenSolarMax.Game.Utils;
using OpenSolarMax.Mods.Common.Components;
using OpenSolarMax.Mods.S2.Components;
using OpenSolarMax.Mods.S2.Systems;

namespace OpenSolarMax.Mods.S2.Tests;

public class SelectionRingAndManeuveringLineAppearanceTests
{
    static SelectionRingAndManeuveringLineAppearanceTests()
    {
        // 与游戏启动一致地注册颜色转换器，使配置中的颜色字符串能够绑定为颜色。
        TypeDescriptor.AddAttributes(
            typeof(Color),
            new TypeConverterAttribute(typeof(ColorConverter))
        );
    }

    public sealed record RingAppearanceCase(
        float BaseRadiusMultiplier,
        float ReferenceRadius,
        float ProjectionScale,
        float UiDrawScale,
        float ExpectedRadius,
        float RingOffset,
        float RingThickness,
        float RingAlpha
    );

    public static TheoryData<string, RingAppearanceCase> RingCases =>
        new()
        {
            { "应用第一组圆圈配置", new(1.5f, 20f, 0.5f, 1f, 15f, -2f, 2f, 0.4f) },
            { "应用第二组圆圈配置", new(2.25f, 16f, 0.75f, 1f, 27f, 3f, 5f, 0.9f) },
            { "按 UI 绘制倍率保持圆环外观配置值", new(1.5f, 20f, 0.5f, 2f, 15f, -2f, 2f, 0.4f) },
        };

    public sealed record LineAppearanceCase(
        float BaseRadiusMultiplier,
        float SourceRadius,
        float TargetRadius,
        float ProjectionScale,
        float UiDrawScale,
        float LineOffset,
        float LineThickness,
        float LineAlpha,
        float TargetX,
        bool TargetHasReferenceSize,
        float ExpectedStart,
        float ExpectedEnd
    );

    public static TheoryData<string, LineAppearanceCase> LineCases =>
        new()
        {
            {
                "按天体目标计算操纵线端点",
                new(1.5f, 20f, 10f, 0.5f, 1f, -2f, 4f, 0.25f, 100f, true, 13f, 94.5f)
            },
            {
                "按光标目标计算操纵线端点",
                new(2.25f, 16f, 0f, 0.75f, 1f, 3f, 1.5f, 0.75f, 80f, false, 30f, 80f)
            },
            {
                "按 UI 绘制倍率缩放天体目标操纵线端点",
                new(1.5f, 20f, 10f, 0.5f, 2f, -2f, 4f, 0.25f, 100f, true, 11f, 96.5f)
            },
            {
                "按 UI 绘制倍率缩放光标目标操纵线端点",
                new(2.25f, 16f, 0f, 0.75f, 2f, 3f, 1.5f, 0.75f, 80f, false, 33f, 80f)
            },
        };

    /// <summary>
    /// 构造外观系统所需的配置，各组数值由用例显式给定。
    /// </summary>
    private static (
        IConfiguration Visualization,
        IConfiguration Appearance,
        IConfiguration SelectionRing
    ) BuildConfigs(
        float baseRadiusMultiplier,
        float ringOffset,
        float ringThickness,
        float ringAlpha,
        float lineOffset,
        float lineThickness,
        float lineAlpha
    )
    {
        var visualization = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["base_radius_multiplier"] = baseRadiusMultiplier.ToString(
                        CultureInfo.InvariantCulture
                    ),
                }
            )
            .Build();

        var appearance = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ring:offset"] = ringOffset.ToString(CultureInfo.InvariantCulture),
                    ["ring:thickness"] = ringThickness.ToString(CultureInfo.InvariantCulture),
                    ["ring:alpha"] = ringAlpha.ToString(CultureInfo.InvariantCulture),
                    ["ring:blocked:color"] = "red",
                    ["line:offset"] = lineOffset.ToString(CultureInfo.InvariantCulture),
                    ["line:thickness"] = lineThickness.ToString(CultureInfo.InvariantCulture),
                    ["line:alpha"] = lineAlpha.ToString(CultureInfo.InvariantCulture),
                    ["line:color"] = "white",
                    ["line:blocked:color"] = "red",
                }
            )
            .Build();

        var selectionRing = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["color"] = "white" })
            .Build();

        return (visualization, appearance, selectionRing);
    }

    /// <summary>
    /// 创建具有参考半径的天体与具有投影缩放和 UI 绘制倍率的视图。
    /// </summary>
    private static (World World, Entity Planet, Entity View) CreateWorld(
        float referenceRadius,
        float projectionScale,
        float uiDrawScale
    )
    {
        var world = World.Create();
        var planet = world.Create(new ReferenceSize { Radius = referenceRadius });
        var view = world.Create(
            new Projection { WorldToScreenHorizontalScale = projectionScale },
            new RenderSettings { UiDrawScale = uiDrawScale }
        );
        return (world, planet, view);
    }

    /// <summary>
    /// 为天体与视图创建选中圈或候选圈，并写入对应的关系索引。
    /// </summary>
    private static Entity AddRing(World world, Entity planet, Entity view, bool candidate)
    {
        var ring = world.Create();
        ring.Add(new Shape());

        if (candidate)
        {
            var relationship = new PlanetCandidateRing(planet, ring, view);
            var relationshipEntity = world.Create(relationship);
            ring.Add(
                new PlanetCandidateRing.AsRing { Relationship = (relationshipEntity, relationship) }
            );
        }
        else
        {
            var relationship = new PlanetSelectionRing(planet, ring, view);
            var relationshipEntity = world.Create(relationship);
            ring.Add(
                new PlanetSelectionRing.AsRing { Relationship = (relationshipEntity, relationship) }
            );
        }

        return ring;
    }

    /// <summary>
    /// 创建具有出发天体、目标与关系索引的操纵线实体。
    /// </summary>
    private static (World World, Entity Line) AddLineWorld(LineAppearanceCase data)
    {
        var (world, source, view) = CreateWorld(
            data.SourceRadius,
            data.ProjectionScale,
            data.UiDrawScale
        );
        view.Set(
            new Projection
            {
                WorldToScreen = Matrix.Identity,
                WorldToScreenHorizontalScale = data.ProjectionScale,
            }
        );

        var target = world.Create(
            new AbsoluteTransform { Translation = new Vector3(data.TargetX, 0, 0) }
        );
        if (data.TargetHasReferenceSize)
            target.Add(new ReferenceSize { Radius = data.TargetRadius });

        var line = world.Create();
        line.Add(
            new Shape(),
            new ScreenTransform(),
            new ManeuveringLineReachability { Reachable = true }
        );

        var sourceRelationship = new PlanetManeuveringLineSource(source, line, view);
        var sourceRelationshipEntity = world.Create(sourceRelationship);
        line.Add(
            new PlanetManeuveringLineSource.AsLine
            {
                Relationship = (sourceRelationshipEntity, sourceRelationship),
            }
        );

        var targetRelationship = new ManeuveringLineTarget(target, line, view);
        var targetRelationshipEntity = world.Create(targetRelationship);
        line.Add(
            new ManeuveringLineTarget.AsLine
            {
                Relationship = (targetRelationshipEntity, targetRelationship),
            }
        );

        return (world, line);
    }

    [Theory]
    [MemberData(nameof(RingCases))]
    public void 按配置计算选中圈与候选圈外观(string caseName, RingAppearanceCase data)
    {
        // 数据准备阶段，创建天体、视图、选中圈与候选圈，并为系统准备用例给定的配置。
        var (world, planet, view) = CreateWorld(
            data.ReferenceRadius,
            data.ProjectionScale,
            data.UiDrawScale
        );
        var selectionRing = AddRing(world, planet, view, candidate: false);
        var candidateRing = AddRing(world, planet, view, candidate: true);
        var (visualization, appearance, selectionRingConfigs) = BuildConfigs(
            data.BaseRadiusMultiplier,
            data.RingOffset,
            data.RingThickness,
            data.RingAlpha,
            lineOffset: 0,
            lineThickness: 1,
            lineAlpha: 1
        );
        var system = new CalculateSelectionRingsAndManeuveringLinesAppearanceSystem(
            world,
            visualization,
            appearance,
            selectionRingConfigs
        );

        // 执行被测功能，调用一次系统更新计算选中圈与候选圈外观。
        system.Update();
        var selectionShape = selectionRing.Get<Shape>();
        var candidateShape = candidateRing.Get<Shape>();

        // 断言选中圈几何半径等于用例期待值。
        Assert.Equal(data.ExpectedRadius, selectionShape.Geometry.AsT0.Radius);
        // 断言候选圈几何半径等于用例期待值。
        Assert.Equal(data.ExpectedRadius, candidateShape.Geometry.AsT0.Radius);
        // 断言选中圈偏移等于配置值。
        Assert.Equal(data.RingOffset, selectionShape.BorderOffset);
        // 断言候选圈偏移等于配置值。
        Assert.Equal(data.RingOffset, candidateShape.BorderOffset);
        // 断言选中圈厚度等于配置值。
        Assert.Equal(data.RingThickness, selectionShape.BorderThickness);
        // 断言候选圈厚度等于配置值。
        Assert.Equal(data.RingThickness, candidateShape.BorderThickness);
        // 断言选中圈透明度等于配置值。
        Assert.Equal(data.RingAlpha, selectionShape.Alpha);
        // 断言候选圈透明度等于配置值。
        Assert.Equal(data.RingAlpha, candidateShape.Alpha);
        // 断言选中圈使用向内描边。
        Assert.Equal(Shape.ThicknessAlignment.Inside, selectionShape.BorderAlignment);
        // 断言候选圈使用向内描边。
        Assert.Equal(Shape.ThicknessAlignment.Inside, candidateShape.BorderAlignment);
    }

    [Theory]
    [MemberData(nameof(LineCases))]
    public void 按配置计算操纵线端点与样式(string caseName, LineAppearanceCase data)
    {
        // 数据准备阶段，创建出发天体、目标与操纵线，并为系统准备用例给定的配置。
        var (world, line) = AddLineWorld(data);
        var (visualization, appearance, selectionRingConfigs) = BuildConfigs(
            data.BaseRadiusMultiplier,
            ringOffset: 0,
            ringThickness: 1,
            ringAlpha: 1,
            data.LineOffset,
            data.LineThickness,
            data.LineAlpha
        );
        var system = new CalculateSelectionRingsAndManeuveringLinesAppearanceSystem(
            world,
            visualization,
            appearance,
            selectionRingConfigs
        );

        // 执行被测功能，调用一次系统更新计算操纵线端点与样式。
        system.Update();
        var shape = line.Get<Shape>();
        var geometry = shape.Geometry.AsT2;

        // 断言操纵线起点等于用例期待值。
        Assert.Equal(data.ExpectedStart, geometry.StartX);
        // 断言操纵线终点等于用例期待值。
        Assert.Equal(data.ExpectedEnd, geometry.EndX);
        // 断言操纵线线宽等于配置值。
        Assert.Equal(data.LineThickness, shape.BorderThickness);
        // 断言操纵线透明度等于配置值。
        Assert.Equal(data.LineAlpha, shape.Alpha);
    }
}
