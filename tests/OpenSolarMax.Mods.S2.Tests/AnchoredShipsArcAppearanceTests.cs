// 飞船数目圈外观计算
//
// CalculateAnchoredShipsArcsAndLabelsAppearanceSystem 根据配置指定的基准倍数、圆圈偏移、厚度与透明度，
// 计算多阵营舰船构成弧的屏幕几何与样式。
//
// 适用前提：
// - 天体具有 ReferenceSize 与 AnchoredShipsDisplayData，视图具有 Projection。
// - 构成弧具有天体关系与世界到屏幕投影关系。
//
// 行为规格：
// - 构成弧的几何半径 Shape.Arc.Radius 等于 ReferenceSize.Radius 乘以配置基准倍数再乘投影缩放，且不包含描边偏移。
// - 构成弧分别写入配置偏移、厚度与透明度，并使用向内描边。

using System.Globalization;
using Arch.Core;
using Arch.Core.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Xna.Framework;
using Nine.Assets;
using OpenSolarMax.Mods.Common.Components;
using OpenSolarMax.Mods.S2.Components;
using OpenSolarMax.Mods.S2.Systems;
using Zio;

namespace OpenSolarMax.Mods.S2.Tests;

public class AnchoredShipsArcAppearanceTests
{
    public sealed record ArcAppearanceCase(
        float BaseRadiusMultiplier,
        float ReferenceRadius,
        float ProjectionScale,
        float ExpectedRadius,
        float RingOffset,
        float RingThickness,
        float RingAlpha
    );

    public static TheoryData<string, ArcAppearanceCase> ArcCases =>
        new()
        {
            { "应用第一组构成弧配置", new(1.5f, 20f, 0.5f, 15f, -2f, 2f, 0.25f) },
            { "应用第二组构成弧配置", new(2.25f, 16f, 0.75f, 27f, 3f, 5f, 0.75f) },
        };

    /// <summary>
    /// 提供不加载实际资产的资产管理器，使测试无需读取游戏资源。
    /// </summary>
    private sealed class StubAssetsManager : IAssetsManager
    {
        public T Load<T>(in UPath path, bool cache = true) => default!;

        public void Unload<T>(in UPath path) { }

        public void Dispose() { }
    }

    /// <summary>
    /// 构造构成弧外观系统所需的配置，各组数值由用例显式给定。
    /// </summary>
    private static (IConfiguration Visualization, IConfiguration AnchoredShips) BuildConfigs(
        ArcAppearanceCase data
    )
    {
        var visualization = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["base_radius_multiplier"] = data.BaseRadiusMultiplier.ToString(
                        CultureInfo.InvariantCulture
                    ),
                }
            )
            .Build();

        var anchoredShips = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["text:size"] = "28",
                    ["shadow:distance"] = "2",
                    ["shadow:density"] = "0.6",
                    ["label:offset_multipliers:x"] = "0.6",
                    ["label:offset_multipliers:y"] = "0.72",
                    ["ring:offset"] = data.RingOffset.ToString(CultureInfo.InvariantCulture),
                    ["ring:thickness"] = data.RingThickness.ToString(CultureInfo.InvariantCulture),
                    ["ring:alpha"] = data.RingAlpha.ToString(CultureInfo.InvariantCulture),
                    ["ring:label:radius_multiplier"] = "3",
                    ["ring:gap:deg"] = "0",
                }
            )
            .Build();

        return (visualization, anchoredShips);
    }

    /// <summary>
    /// 创建具有参考半径与显示数据的天体、视图，以及带关系索引的构成弧。
    /// </summary>
    private static (World World, Entity Arc) AddArcWorld(ArcAppearanceCase data)
    {
        var world = World.Create();
        var team = world.Create();
        var planet = world.Create(
            new ReferenceSize { Radius = data.ReferenceRadius },
            new AnchoredShipsDisplayData
            {
                Parties = [team],
                PartiesSet = [team],
                Weights = [1],
                Colors = [Color.White],
                Texts = ["1"],
                ArcAngles = [0, MathF.PI / 2],
                LabelledParties = [team],
            }
        );
        var view = world.Create(
            new Projection { WorldToScreenHorizontalScale = data.ProjectionScale }
        );
        var arc = world.Create();
        arc.Add(new Shape());

        var arcRelationship = new PlanetAnchoredShipsArc(planet, arc, team);
        var arcRelationshipEntity = world.Create(arcRelationship);
        arc.Add(
            new PlanetAnchoredShipsArc.AsArc
            {
                Relationship = (arcRelationshipEntity, arcRelationship),
            }
        );

        var projectionRelationship = new WorldToScreenProjection(
            planet,
            arc,
            view,
            projectRotation: false
        );
        var projectionRelationshipEntity = world.Create(projectionRelationship);
        arc.Add(
            new WorldToScreenProjection.AsTarget
            {
                Relationship = (projectionRelationshipEntity, projectionRelationship),
            }
        );

        return (world, arc);
    }

    [Theory]
    [MemberData(nameof(ArcCases))]
    public void 按配置计算飞船数目圈外观(string caseName, ArcAppearanceCase data)
    {
        // 数据准备阶段，创建天体、视图与构成弧，并为系统准备用例给定的配置。
        var (world, arc) = AddArcWorld(data);
        var (visualization, anchoredShips) = BuildConfigs(data);
        var system = new CalculateAnchoredShipsArcsAndLabelsAppearanceSystem(
            world,
            new StubAssetsManager(),
            visualization,
            anchoredShips
        );

        // 执行被测功能，调用一次系统更新计算构成弧外观。
        system.Update();
        var shape = arc.Get<Shape>();
        var geometry = shape.Geometry.AsT1;

        // 断言构成弧几何半径等于用例期待值。
        Assert.Equal(data.ExpectedRadius, geometry.Radius);
        // 断言构成弧偏移等于配置值。
        Assert.Equal(data.RingOffset, shape.BorderOffset);
        // 断言构成弧厚度等于配置值。
        Assert.Equal(data.RingThickness, shape.BorderThickness);
        // 断言构成弧透明度等于配置值。
        Assert.Equal(data.RingAlpha, shape.Alpha);
        // 断言构成弧使用向内描边。
        Assert.Equal(Shape.ThicknessAlignment.Inside, shape.BorderAlignment);
    }
}
