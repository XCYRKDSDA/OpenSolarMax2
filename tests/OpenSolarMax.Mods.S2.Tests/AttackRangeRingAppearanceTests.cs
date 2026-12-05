// 攻击范围圆环外观计算
//
// CalculateAttackRangeRingAppearanceSystem 按天体的攻击范围与视图投影计算攻击范围圆环的几何，并在样式上应用配置。
// 它读取圆环关系索引、天体的攻击范围与视图的投影，写入圆环的形状组件。
//
// - 圆环半径等于天体攻击范围乘以视图投影缩放。
// - 圆环几何为圆形，填充透明。
// - 圆环的虚线样式与配置一致。
// - 圆环的透明度与配置一致。
// - 圆环的线宽与配置一致。
// - 圆环的颜色与配置一致。

using System.ComponentModel;
using System.Globalization;
using Apos.Shapes;
using Arch.Core;
using Arch.Core.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Xna.Framework;
using OpenSolarMax.Game.Utils;
using OpenSolarMax.Mods.Common.Components;
using OpenSolarMax.Mods.S2.Components;
using OpenSolarMax.Mods.S2.Systems;

namespace OpenSolarMax.Mods.S2.Tests;

public class AttackRangeRingAppearanceTests
{
    static AttackRangeRingAppearanceTests()
    {
        // 与游戏启动一致地注册颜色转换器，使配置中的颜色字符串能够绑定为颜色。
        TypeDescriptor.AddAttributes(
            typeof(Color),
            new TypeConverterAttribute(typeof(ColorConverter))
        );
    }

    /// <summary>
    /// 样式应用用例取两组各不相同的配置值，线宽、透明度、颜色、虚线段数与实线占比均不同。
    /// </summary>
    public static TheoryData<string, float, float, string, Color, int, float> StyleCases =>
        new()
        {
            { "应用第一组样式配置", 3.5f, 0.25f, "#20a060", new Color(32, 160, 96), 20, 0.75f },
            { "应用第二组样式配置", 1.0f, 0.8f, "#c04080", new Color(192, 64, 128), 6, 0.3f },
        };

    /// <summary>
    /// 构造一份攻击范围圆环样式配置，各键位于配置根部，取值任意。
    /// </summary>
    private static IConfiguration BuildConfig(
        float thickness,
        float alpha,
        string color,
        int dashCount,
        float dashFill
    )
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["thickness"] = thickness.ToString(CultureInfo.InvariantCulture),
                    ["alpha"] = alpha.ToString(CultureInfo.InvariantCulture),
                    ["color"] = color,
                    ["dash:count"] = dashCount.ToString(CultureInfo.InvariantCulture),
                    ["dash:fill"] = dashFill.ToString(CultureInfo.InvariantCulture),
                }
            )
            .Build();
    }

    /// <summary>
    /// 在世界中创建一个攻击范围圆环实体，携带关系索引与形状；天体具有给定攻击范围，视图具有给定投影缩放。
    /// </summary>
    private static (World World, Entity Ring) AddRingWorld(float attackRange, float projectionScale)
    {
        var world = World.Create();
        var target = world.Create(new AttackRange { Range = attackRange });
        var view = world.Create(new Projection { WorldToScreenHorizontalScale = projectionScale });
        var ring = world.Create();
        var relationship = new PointedEntityAttackRangeRing(target, ring, view);
        var relationshipEntity = world.Create(relationship);
        ring.Add(
            new PointedEntityAttackRangeRing.AsRing
            {
                Relationship = (relationshipEntity, relationship),
            },
            new Shape()
        );
        return (world, ring);
    }

    [Fact]
    public void 按攻击范围与投影缩放计算圆环半径()
    {
        // 数据准备阶段，创建攻击范围为 120 的天体、投影缩放为 0.5 的视图与携带关系索引和形状的圆环实体，
        // 并以一份任意取值的样式配置准备被测系统。
        var (world, ring) = AddRingWorld(120f, 0.5f);
        var system = new CalculateAttackRangeRingAppearanceSystem(
            world,
            BuildConfig(3.5f, 0.25f, "#20a060", 20, 0.75f)
        );

        // 执行被测功能，调用一次系统更新计算圆环外观。
        system.Update();
        var shape = ring.Get<Shape>();

        // 断言圆环几何为圆形。
        Assert.True(shape.Geometry.IsT0);
        // 断言圆环半径等于攻击范围乘以投影缩放。
        Assert.Equal(60f, shape.Geometry.AsT0.Radius);
        // 断言圆环填充透明。
        Assert.Equal((Gradient)Color.Transparent, shape.Fill);
    }

    [Theory]
    [MemberData(nameof(StyleCases))]
    public void 按配置应用圆环样式(
        string caseName,
        float thickness,
        float alpha,
        string color,
        Color expectedColor,
        int dashCount,
        float dashFill
    )
    {
        // 数据准备阶段，创建携带关系索引和形状的圆环实体，并以用例参数给定的一组样式配置准备被测系统。
        var (world, ring) = AddRingWorld(120f, 0.5f);
        var system = new CalculateAttackRangeRingAppearanceSystem(
            world,
            BuildConfig(thickness, alpha, color, dashCount, dashFill)
        );

        // 执行被测功能，调用一次系统更新计算圆环外观。
        system.Update();
        var shape = ring.Get<Shape>();

        // 断言圆环线宽与配置一致。
        Assert.Equal(thickness, shape.BorderThickness);
        // 断言圆环透明度与配置一致。
        Assert.Equal(alpha, shape.Alpha);
        // 断言圆环颜色与配置一致。
        Assert.Equal((Gradient)expectedColor, shape.Border);
        // 断言圆环虚线样式与配置一致。
        Assert.Equal(DashStyle.FromCount(dashCount, dashFill), shape.Dash);
    }
}
