using Arch.Core;
using Arch.System;
using Arch.System.SourceGenerator;
using OpenSolarMax.Ecs;
using OpenSolarMax.Ecs.Systems;
using OpenSolarMax.Game.Modding;
using OpenSolarMax.Mods.Common.Components;
using OpenSolarMax.Mods.Common.Systems;
using OpenSolarMax.Mods.S2.Components;

namespace OpenSolarMax.Mods.S2.Systems;

[SimulateSystem, LateUpdate]
[
    ReadCurr(typeof(TreeRelationship<Anchorage>.AsChild)),
    ReadCurr(typeof(InTeam.AsAffiliate)),
    ReadCurr(typeof(JumpingStatus)),
    Calc(typeof(JumpingShipsRegistry))
]
[ExecuteAfter(typeof(ApplyAnimationSystem), "默认动画系统优先执行", typeof(JumpingShipsRegistry))]
public sealed partial class CountJumpingShipsSystem(World world) : ICalcSystem
{
    [Query]
    [All<TreeRelationship<Anchorage>.AsChild, JumpingStatus, InTeam.AsAffiliate>]
    private static void CountJumpingShips(
        Entity ship,
        in TreeRelationship<Anchorage>.AsChild asChild,
        in JumpingStatus jumpingStatus,
        in InTeam.AsAffiliate asAffiliate,
        // 目的地 -> (阵营, 舰船)...
        [Data] Dictionary<Entity, List<(Entity, Entity)>> jumpingShips
    )
    {
        if (asChild.Relationship is not null || jumpingStatus.State == JumpingState.Idle)
            return;

        var destination = jumpingStatus.Task.DestinationPlanet;
        var team = asAffiliate.Relationship!.Value.Copy.Team;

        if (jumpingShips.TryGetValue(destination, out var records))
            records.Add((team, ship));
        else
            jumpingShips.Add(destination, [(team, ship)]);
    }

    [Query]
    [All<JumpingShipsRegistry>]
    private static void UpdateJumpingShipsRegistry(
        Entity destination,
        ref JumpingShipsRegistry shipRegistry,
        [Data] Dictionary<Entity, List<(Entity Team, Entity Ship)>> jumpingShips
    )
    {
        if (!jumpingShips.TryGetValue(destination, out var shipInfos))
        {
            shipRegistry.IncomingShips = Enumerable.Empty<Entity>().ToLookup(_ => default(Entity));
            return;
        }

        shipRegistry.IncomingShips = shipInfos.ToLookup(p => p.Team, p => p.Ship);
    }

    public void Update()
    {
        Dictionary<Entity, List<(Entity, Entity)>> jumpingShips = [];
        CountJumpingShipsQuery(world, jumpingShips);
        UpdateJumpingShipsRegistryQuery(world, jumpingShips);
    }
}
