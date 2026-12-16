// 天体概念创建
//
// 验证 CelestialBody、Planet、Tower、Starbase、Dilator 与 TemporaryDilator 创建时写入的组件。
// 当前覆盖创建时的点选命中半径：CelestialBody 和 Planet 使用创建描述中的 ReferenceRadius，
// Tower、Starbase、Dilator 与 TemporaryDilator 使用配置中的 reference_radius。
//
// 行为规格：
// - 天体参考半径小于 32 时，命中半径为 150 * (参考半径 / 64) + (1 - 2 * (参考半径 / 64)) * 50。
// - 天体参考半径大于等于 32 时，命中半径为 150 * (参考半径 / 64)。
// - CelestialBody 和 Planet 使用创建描述中的 ReferenceRadius。
// - Tower、Starbase、Dilator 与 TemporaryDilator 使用配置中的 reference_radius。

// TODO: 后续补充上述概念其他组件的创建行为。

using System.Globalization;
using Arch.Buffer;
using Arch.Core;
using Arch.Core.Extensions;
using Microsoft.Extensions.Configuration;
using Nine.Assets;
using OpenSolarMax.Mods.S2.Components;
using OpenSolarMax.Mods.S2.Concepts;
using OpenSolarMax.Mods.TestFixtures;
using Zio;

namespace OpenSolarMax.Mods.S2.Tests;

public class CelestialBodyConceptsTest
{
    /// <summary>
    /// 参考半径用例覆盖 19.2、25.6、32 与 38.4，对应命中半径 65、70、75 与 90。
    /// </summary>
    public static TheoryData<float, float> ReferenceRadiusCases =>
        new()
        {
            { 19.2f, 65f },
            { 25.6f, 70f },
            { 32f, 75f },
            { 38.4f, 90f },
        };

    /// <summary>
    /// 配置尺寸用例覆盖小于 32 与大于等于 32 两个区间，对应命中半径 65 与 75。
    /// </summary>
    public static TheoryData<float, float> ConfiguredReferenceRadiusCases =>
        new() { { 19.2f, 65f }, { 32f, 75f } };

    /// <summary>
    /// 返回不加载实际资产的资产管理器，使测试可以创建天体而无需读取游戏资源。
    /// </summary>
    private sealed class StubAssetsManager : IAssetsManager
    {
        public T Load<T>(in UPath path, bool cache = true) => default!;

        public void Unload<T>(in UPath path) { }

        public void Dispose() { }
    }

    /// <summary>
    /// 构造天体概念应用器所需的配置，轨道角度均取零。
    /// </summary>
    private static IConfiguration BuildConfig(float referenceRadius)
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["reference_radius"] = referenceRadius.ToString(CultureInfo.InvariantCulture),
                    ["volume"] = "1",
                    ["population"] = "1",
                    ["produce_speed"] = "1",
                    ["attack_range"] = "1",
                    ["cooldown"] = "0.2",
                    ["orbit:pitch:min:rad"] = "0",
                    ["orbit:pitch:max:rad"] = "0",
                    ["orbit:roll:min:rad"] = "0",
                    ["orbit:roll:max:rad"] = "0",
                }
            )
            .Build();
    }

    [Theory]
    [MemberData(nameof(ReferenceRadiusCases))]
    public void 创建天体时按参考半径设置点选命中半径(float referenceRadius, float expectedHitRadius)
    {
        // 数据准备阶段，创建空实体、概念工厂替身、资产管理器替身、天体应用器与命令缓冲。
        var world = World.Create();
        var entity = world.Create(CelestialBodyDefinition.Signature);
        var factory = new RecordingConceptFactory();
        var applier = new CelestialBodyApplier(
            new StubAssetsManager(),
            factory,
            BuildConfig(referenceRadius)
        );
        var commandBuffer = new CommandBuffer();

        // 执行被测功能，以给定参考半径创建天体，再回放命令缓冲使组件生效。
        applier.Apply(
            commandBuffer,
            entity,
            new CelestialBodyDescription
            {
                Shape = "shape",
                Texture = "texture",
                GlowTexture = "glow",
                ReferenceRadius = referenceRadius,
                Volume = 1,
            }
        );
        commandBuffer.Playback(world);

        // 断言实体上的点选命中半径等于用例期待值。
        Assert.Equal(expectedHitRadius, entity.Get<Pickable>().HitRadius);
    }

    [Theory]
    [MemberData(nameof(ReferenceRadiusCases))]
    public void 创建星球时按参考半径设置点选命中半径(float referenceRadius, float expectedHitRadius)
    {
        // 数据准备阶段，创建空实体、概念工厂替身、资产管理器替身、星球应用器与命令缓冲。
        var world = World.Create();
        var entity = world.Create(PlanetDefinition.Signature);
        var factory = new RecordingConceptFactory();
        var applier = new PlanetApplier(
            new StubAssetsManager(),
            factory,
            BuildConfig(referenceRadius)
        );
        var commandBuffer = new CommandBuffer();

        // 执行被测功能，以给定参考半径创建星球，再回放命令缓冲使组件生效。
        applier.Apply(
            commandBuffer,
            entity,
            new PlanetDescription
            {
                ReferenceRadius = referenceRadius,
                Volume = 1,
                Population = 1,
                ProduceSpeed = 1,
            }
        );
        commandBuffer.Playback(world);

        // 断言实体上的点选命中半径等于用例期待值。
        Assert.Equal(expectedHitRadius, entity.Get<Pickable>().HitRadius);
    }

    [Theory]
    [MemberData(nameof(ConfiguredReferenceRadiusCases))]
    public void 创建炮塔时按配置参考半径设置点选命中半径(
        float referenceRadius,
        float expectedHitRadius
    )
    {
        // 数据准备阶段，创建空实体、概念工厂替身、资产管理器替身、炮塔应用器与命令缓冲。
        var world = World.Create();
        var entity = world.Create(TowerDefinition.Signature);
        var factory = new RecordingConceptFactory();
        var applier = new TowerApplier(
            new StubAssetsManager(),
            factory,
            BuildConfig(referenceRadius)
        );
        var commandBuffer = new CommandBuffer();

        // 执行被测功能，以给定参考半径配置创建炮塔，再回放命令缓冲使组件生效。
        applier.Apply(commandBuffer, entity, new TowerDescription());
        commandBuffer.Playback(world);

        // 断言实体上的点选命中半径等于用例期待值。
        Assert.Equal(expectedHitRadius, entity.Get<Pickable>().HitRadius);
    }

    [Theory]
    [MemberData(nameof(ConfiguredReferenceRadiusCases))]
    public void 创建基地时按配置参考半径设置点选命中半径(
        float referenceRadius,
        float expectedHitRadius
    )
    {
        // 数据准备阶段，创建空实体、概念工厂替身、资产管理器替身、基地应用器与命令缓冲。
        var world = World.Create();
        var entity = world.Create(StarbaseDefinition.Signature);
        var factory = new RecordingConceptFactory();
        var applier = new StarbaseApplier(
            new StubAssetsManager(),
            factory,
            BuildConfig(referenceRadius)
        );
        var commandBuffer = new CommandBuffer();

        // 执行被测功能，以给定参考半径配置创建基地，再回放命令缓冲使组件生效。
        applier.Apply(commandBuffer, entity, new StarbaseDescription());
        commandBuffer.Playback(world);

        // 断言实体上的点选命中半径等于用例期待值。
        Assert.Equal(expectedHitRadius, entity.Get<Pickable>().HitRadius);
    }

    [Theory]
    [MemberData(nameof(ConfiguredReferenceRadiusCases))]
    public void 创建Dilator时按配置参考半径设置点选命中半径(
        float referenceRadius,
        float expectedHitRadius
    )
    {
        // 数据准备阶段，创建空实体、概念工厂替身、资产管理器替身、dilator 应用器与命令缓冲。
        var world = World.Create();
        var entity = world.Create(DilatorDefinition.Signature);
        var factory = new RecordingConceptFactory();
        var applier = new DilatorApplier(
            new StubAssetsManager(),
            factory,
            BuildConfig(referenceRadius)
        );
        var commandBuffer = new CommandBuffer();

        // 执行被测功能，以给定参考半径配置创建非首府 dilator，再回放命令缓冲使组件生效。
        applier.Apply(commandBuffer, entity, new DilatorDescription { Capital = false });
        commandBuffer.Playback(world);

        // 断言实体上的点选命中半径等于用例期待值。
        Assert.Equal(expectedHitRadius, entity.Get<Pickable>().HitRadius);
    }

    [Theory]
    [MemberData(nameof(ConfiguredReferenceRadiusCases))]
    public void 创建临时Dilator时按配置参考半径设置点选命中半径(
        float referenceRadius,
        float expectedHitRadius
    )
    {
        // 数据准备阶段，创建空实体、概念工厂替身、资产管理器替身、临时 dilator 应用器与命令缓冲。
        var world = World.Create();
        var entity = world.Create(TemporaryDilatorDefinition.Signature);
        var factory = new RecordingConceptFactory();
        var applier = new TemporaryDilatorApplier(
            new StubAssetsManager(),
            factory,
            BuildConfig(referenceRadius)
        );
        var commandBuffer = new CommandBuffer();

        // 执行被测功能，以给定参考半径配置创建临时 dilator，再回放命令缓冲使组件生效。
        applier.Apply(commandBuffer, entity, new TemporaryDilatorDescription());
        commandBuffer.Playback(world);

        // 断言实体上的点选命中半径等于用例期待值。
        Assert.Equal(expectedHitRadius, entity.Get<Pickable>().HitRadius);
    }
}
