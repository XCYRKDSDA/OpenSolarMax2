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
        var orbit = new PlanetGeostationaryOrbit { Radius = 10, Period = 5 };
        var world = World.Create();
        var team = world.Create();
        var planet = AddPlanet(world, shipsProduced, team, orbit);
        var factory = new RecordingConceptFactory();
        var system = new SettleProductionSystem(world, factory);
        var commandBuffer = new CommandBuffer();

        system.Update(commandBuffer);
        commandBuffer.Playback(world);

        var shipCalls = factory.Calls.Where(c => c.Description is ShipDescription).ToList();
        Assert.Equal(shipsProduced, shipCalls.Count);
        foreach (var call in shipCalls)
        {
            var description = (ShipDescription)call.Description;
            Assert.Equal(ConceptNames.Ship, call.Key);
            Assert.Equal(team, description.Team);
            Assert.Equal(planet, description.Planet);
            Assert.Equal(orbit, description.PlanetOrbit);
        }

        var pulseCalls = factory
            .Calls.Where(c => c.Description is ShipBornPulseDescription)
            .ToList();
        Assert.Equal(shipsProduced, pulseCalls.Count);
        var shipEntities = shipCalls.Select(c => c.Created).ToHashSet();
        var pulseTargets = pulseCalls
            .Select(c => ((ShipBornPulseDescription)c.Description).Ship)
            .ToHashSet();
        Assert.Equal(shipEntities, pulseTargets);
        foreach (var call in pulseCalls)
        {
            var description = (ShipBornPulseDescription)call.Description;
            Assert.Equal(team, description.Team);
        }

        var effects = CollectPostBornEffects(world);
        Assert.Equal(shipsProduced, effects.Count);
        foreach (var effect in effects)
            Assert.Equal(TimeSpan.Zero, effect.TimeElapsed);

        Assert.Equal(0, planet.Get<ProductionState>().ShipsProducedThisFrame);
    }

    [Fact]
    public void 跳过没有阵营归属的星球()
    {
        var orbit = new PlanetGeostationaryOrbit { Radius = 10, Period = 5 };
        var world = World.Create();
        var planet = AddPlanet(world, 3, null, orbit);
        var factory = new RecordingConceptFactory();
        var system = new SettleProductionSystem(world, factory);
        var commandBuffer = new CommandBuffer();

        system.Update(commandBuffer);
        commandBuffer.Playback(world);

        Assert.Empty(factory.Calls);
        Assert.Empty(CollectPostBornEffects(world));
        Assert.Equal(3, planet.Get<ProductionState>().ShipsProducedThisFrame);
    }

    [Fact]
    public void 独立结算多个星球()
    {
        var orbit = new PlanetGeostationaryOrbit { Radius = 10, Period = 5 };
        var world = World.Create();
        var teamA = world.Create();
        var teamB = world.Create();
        var planetA = AddPlanet(world, 2, teamA, orbit);
        var planetB = AddPlanet(world, 1, teamB, orbit);
        var factory = new RecordingConceptFactory();
        var system = new SettleProductionSystem(world, factory);
        var commandBuffer = new CommandBuffer();

        system.Update(commandBuffer);
        commandBuffer.Playback(world);

        var shipCalls = factory.Calls.Where(c => c.Description is ShipDescription).ToList();
        Assert.Equal(3, shipCalls.Count);
        Assert.Equal(2, shipCalls.Count(c => ((ShipDescription)c.Description).Team == teamA));
        Assert.Equal(1, shipCalls.Count(c => ((ShipDescription)c.Description).Team == teamB));
        foreach (var call in shipCalls)
        {
            var description = (ShipDescription)call.Description;
            var expectedPlanet = description.Team == teamA ? planetA : planetB;
            Assert.Equal(expectedPlanet, description.Planet);
        }

        Assert.Equal(3, CollectPostBornEffects(world).Count);
        Assert.Equal(0, planetA.Get<ProductionState>().ShipsProducedThisFrame);
        Assert.Equal(0, planetB.Get<ProductionState>().ShipsProducedThisFrame);
    }
}
