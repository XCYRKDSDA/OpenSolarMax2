using Arch.Core;
using Arch.Core.Extensions;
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
    ReadCurr(typeof(InTeam.AsAffiliate)),
    ReadCurr(typeof(AnchoredShipsRegistry)),
    ReadCurr(typeof(ProductionAbility)),
    ReadCurr(typeof(TeamPopulationRegistry)),
    Calc(typeof(ProductionCondition))
]
[ExecuteAfter(typeof(ApplyAnimationSystem), "默认动画系统优先执行", typeof(ProductionCondition))]
public sealed partial class CheckProductionSystem(World world) : ICalcSystem
{
    private static bool CanProduce(
        in InTeam.AsAffiliate asAffiliate,
        in AnchoredShipsRegistry shipsRegistry,
        in ProductionAbility productable
    )
    {
        // 无所属阵营的不生产
        if (asAffiliate.Relationship is null)
            return false;
        var team = asAffiliate.Relationship.Value.Copy.Team;

        // 无己方舰船且有敌方舰船的不生产
        var ships = shipsRegistry.Ships;
        if (ships.All(g => g.Key != team) && ships.Any(g => g.Key != team))
            return false;

        // 己方舰船数量超过星球容量的不生产
        if (ships[team].Count() >= productable.Population)
            return false;

        // 己方各星球舰船总数量超过总容量的不生产
        var populationRegistry =
            asAffiliate.Relationship!.Value.Copy.Team.Get<TeamPopulationRegistry>();
        if (populationRegistry.CurrentPopulation >= populationRegistry.PopulationLimit)
            return false;

        return true;
    }

    [Query]
    [All<ProductionAbility, ProductionState, AnchoredShipsRegistry, InTeam.AsAffiliate>]
    private static void CheckProduction(
        in InTeam.AsAffiliate asAffiliate,
        in AnchoredShipsRegistry shipsRegistry,
        in ProductionAbility productable,
        ref ProductionCondition productionCondition
    )
    {
        productionCondition.IsMet = CanProduce(in asAffiliate, in shipsRegistry, in productable);
    }

    public void Update() => CheckProductionQuery(world);
}
