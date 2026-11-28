// 生产结算
//
// SettleProductionSystem 把星球本帧累计生产的舰船数量转化为实际的舰船实体与出生效果。
// 它读取星球的生产状态、阵营归属与同步轨道，通过概念工厂创建舰船与出生脉冲，通过命令缓冲区记录组件变更。
//
// - 按星球本帧生产数量创建对应数量的舰船，创建请求携带阵营、星球与同步轨道。
// - 每艘新舰船添加出生后效果组件，已经过时间等于零。
// - 每艘新舰船创建一个出生脉冲，指向该舰船并携带同一阵营。
// - 结算后星球本帧生产计数清零。
// - 没有阵营归属的星球被整体跳过。
// - 多个星球各自独立结算。

using Arch.Buffer;
using Arch.Core;
using Arch.Core.Extensions;
using OpenSolarMax.Ecs.Concept;
using OpenSolarMax.Mods.Common.Components;
using OpenSolarMax.Mods.S2.Components;
using OpenSolarMax.Mods.S2.Concepts;
using OpenSolarMax.Mods.S2.Systems;

namespace OpenSolarMax.Mods.S2.Tests;

public class ProductionSettlementTests
{
    /// <summary>
    /// 一次概念创建调用：概念名（没有名称的创建记为 null）、描述与返回的实体。
    /// </summary>
    private sealed record ConceptCall(string? Key, IDescription Description, Entity Created);

    /// <summary>
    /// 记录创建调用的概念工厂替身。每次创建返回一个延迟构造的独立实体，并记录概念名、描述与返回实体。
    /// </summary>
    private sealed class RecordingConceptFactory : IConceptFactory
    {
        public List<ConceptCall> Calls { get; } = [];

        public IReadOnlyDictionary<string, Concept> Concepts { get; } =
            new Dictionary<string, Concept>();

        public Entity Make<T>(World world, CommandBuffer commandBuffer, string key, T description)
            where T : IDescription
        {
            var entity = commandBuffer.Create([]);
            Calls.Add(new ConceptCall(key, description, entity));
            return entity;
        }

        public Entity Make<T>(World world, CommandBuffer commandBuffer, T description)
            where T : IDescription
        {
            var entity = commandBuffer.Create([]);
            Calls.Add(new ConceptCall(null, description, entity));
            return entity;
        }

        public Entity Make(
            World world,
            CommandBuffer commandBuffer,
            string key,
            IDescription description
        ) => throw new NotSupportedException();

        public Entity Make(World world, CommandBuffer commandBuffer, string key) =>
            throw new NotSupportedException();
    }

    /// <summary>
    /// 结算用例：本帧生产数量分别为零艘、一艘、若干艘，全部具有所属阵营。
    /// </summary>
    public static TheoryData<string, int> SettlementCases =>
        new()
        {
            { "结算零艘舰船的生产", 0 },
            { "结算一艘舰船的生产", 1 },
            { "结算若干艘舰船的生产", 3 },
        };

    /// <summary>
    /// 在世界中创建一个星球实体，携带生产状态、阵营归属与同步轨道。阵营为 null 表示没有阵营归属。
    /// </summary>
    private static Entity AddPlanet(
        World world,
        int shipsProduced,
        Entity? team,
        PlanetGeostationaryOrbit orbit
    )
    {
        var planet = world.Create();
        var relationship = team is { } teamEntity
            ? new InTeam.AsAffiliate { Relationship = (teamEntity, new InTeam(teamEntity, planet)) }
            : new InTeam.AsAffiliate();
        planet.Add(
            new ProductionState { ShipsProducedThisFrame = shipsProduced },
            relationship,
            orbit
        );
        return planet;
    }

    /// <summary>
    /// 收集世界中所有出生后效果组件。
    /// </summary>
    private static List<ShipPostBornEffect> CollectPostBornEffects(World world)
    {
        var effects = new List<ShipPostBornEffect>();
        world.Query<ShipPostBornEffect>(
            new QueryDescription().WithAll<ShipPostBornEffect>(),
            (Entity entity, ref ShipPostBornEffect effect) => effects.Add(effect)
        );
        return effects;
    }

    [Theory]
    [MemberData(nameof(SettlementCases))]
    public void 结算星球生产(string caseName, int shipsProduced)
    {
        // 数据准备：创建一个阵营与一个属于该阵营的星球，星球本帧生产数量取用例参数，
        // 并准备记录创建调用的概念工厂替身、被测系统与命令缓冲。
        var orbit = new PlanetGeostationaryOrbit { Radius = 10, Period = 5 };
        var world = World.Create();
        var team = world.Create();
        var planet = AddPlanet(world, shipsProduced, team, orbit);
        var factory = new RecordingConceptFactory();
        var system = new SettleProductionSystem(world, factory);
        var commandBuffer = new CommandBuffer();

        // 执行被测功能：调用一次系统更新结算该星球的生产，再回放命令缓冲使创建的实体与组件生效。
        system.Update(commandBuffer);
        commandBuffer.Playback(world);

        var shipCalls = factory.Calls.Where(c => c.Description is ShipDescription).ToList();
        // 断言：舰船创建调用的次数等于本帧生产数量。
        Assert.Equal(shipsProduced, shipCalls.Count);
        foreach (var call in shipCalls)
        {
            var description = (ShipDescription)call.Description;
            // 断言：舰船创建使用舰船概念。
            Assert.Equal(ConceptNames.Ship, call.Key);
            // 断言：创建请求携带的阵营是星球所属阵营。
            Assert.Equal(team, description.Team);
            // 断言：创建请求携带的星球是该星球本身。
            Assert.Equal(planet, description.Planet);
            // 断言：创建请求携带的同步轨道是星球的同步轨道。
            Assert.Equal(orbit, description.PlanetOrbit);
        }

        var pulseCalls = factory
            .Calls.Where(c => c.Description is ShipBornPulseDescription)
            .ToList();
        // 断言：出生脉冲创建调用的次数等于本帧生产数量。
        Assert.Equal(shipsProduced, pulseCalls.Count);
        var shipEntities = shipCalls.Select(c => c.Created).ToHashSet();
        var pulseTargets = pulseCalls
            .Select(c => ((ShipBornPulseDescription)c.Description).Ship)
            .ToHashSet();
        // 断言：出生脉冲指向的舰船集合与创建的舰船集合一致，即每艘舰船各有一个脉冲。
        Assert.Equal(shipEntities, pulseTargets);
        foreach (var call in pulseCalls)
        {
            var description = (ShipBornPulseDescription)call.Description;
            // 断言：出生脉冲携带的阵营是星球所属阵营。
            Assert.Equal(team, description.Team);
        }

        var effects = CollectPostBornEffects(world);
        // 断言：出生后效果组件的数量等于本帧生产数量。
        Assert.Equal(shipsProduced, effects.Count);
        // 断言：每个出生后效果的已经过时间等于零。
        foreach (var effect in effects)
            Assert.Equal(TimeSpan.Zero, effect.TimeElapsed);

        // 断言：结算后星球的本帧生产计数清零。
        Assert.Equal(0, planet.Get<ProductionState>().ShipsProducedThisFrame);
    }

    [Fact]
    public void 跳过没有阵营归属的星球()
    {
        // 数据准备：创建一个没有阵营归属的星球，本帧生产数量为 3，
        // 并准备记录创建调用的概念工厂替身、被测系统与命令缓冲。
        var orbit = new PlanetGeostationaryOrbit { Radius = 10, Period = 5 };
        var world = World.Create();
        var planet = AddPlanet(world, 3, null, orbit);
        var factory = new RecordingConceptFactory();
        var system = new SettleProductionSystem(world, factory);
        var commandBuffer = new CommandBuffer();

        // 执行被测功能：调用一次系统更新，再回放命令缓冲。
        system.Update(commandBuffer);
        commandBuffer.Playback(world);

        // 断言：概念创建调用列表为空。
        Assert.Empty(factory.Calls);
        // 断言：出生后效果组件列表为空。
        Assert.Empty(CollectPostBornEffects(world));
        // 断言：星球的本帧生产计数保持为 3。
        Assert.Equal(3, planet.Get<ProductionState>().ShipsProducedThisFrame);
    }

    [Fact]
    public void 独立结算多个星球()
    {
        // 数据准备：创建两个阵营与两个星球，星球A属于阵营A、本帧生产数量为 2，
        // 星球B属于阵营B、本帧生产数量为 1，并准备同一个概念工厂替身、被测系统与命令缓冲。
        var orbit = new PlanetGeostationaryOrbit { Radius = 10, Period = 5 };
        var world = World.Create();
        var teamA = world.Create();
        var teamB = world.Create();
        var planetA = AddPlanet(world, 2, teamA, orbit);
        var planetB = AddPlanet(world, 1, teamB, orbit);
        var factory = new RecordingConceptFactory();
        var system = new SettleProductionSystem(world, factory);
        var commandBuffer = new CommandBuffer();

        // 执行被测功能：调用一次系统更新，让两个星球在同一轮里一起结算，再回放命令缓冲。
        system.Update(commandBuffer);
        commandBuffer.Playback(world);

        var shipCalls = factory.Calls.Where(c => c.Description is ShipDescription).ToList();
        // 断言：舰船创建调用总数等于两个星球生产数量之和。
        Assert.Equal(3, shipCalls.Count);
        // 断言：阵营A 的舰船创建调用次数等于星球A 的生产数量。
        Assert.Equal(2, shipCalls.Count(c => ((ShipDescription)c.Description).Team == teamA));
        // 断言：阵营B 的舰船创建调用次数等于星球B 的生产数量。
        Assert.Equal(1, shipCalls.Count(c => ((ShipDescription)c.Description).Team == teamB));
        foreach (var call in shipCalls)
        {
            var description = (ShipDescription)call.Description;
            var expectedPlanet = description.Team == teamA ? planetA : planetB;
            // 断言：每次舰船创建请求携带的星球，与其阵营所属的星球一致。
            Assert.Equal(expectedPlanet, description.Planet);
        }

        // 断言：出生后效果组件总数等于两个星球生产数量之和。
        Assert.Equal(3, CollectPostBornEffects(world).Count);
        // 断言：星球A 的本帧生产计数清零。
        Assert.Equal(0, planetA.Get<ProductionState>().ShipsProducedThisFrame);
        // 断言：星球B 的本帧生产计数清零。
        Assert.Equal(0, planetB.Get<ProductionState>().ShipsProducedThisFrame);
    }
}
