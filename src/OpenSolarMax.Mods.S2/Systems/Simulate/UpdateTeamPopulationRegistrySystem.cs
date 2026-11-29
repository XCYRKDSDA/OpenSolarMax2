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
    ReadCurr(typeof(ProductionAbility)),
    ReadCurr(typeof(PopulationCost)),
    Calc(typeof(TeamPopulationRegistry))
]
[ExecuteAfter(typeof(ApplyAnimationSystem), "默认动画系统优先执行", typeof(TeamPopulationRegistry))]
public sealed partial class UpdateTeamPopulationRegistrySystem(World world) : ICalcSystem
{
    [Query]
    [All<TeamPopulationRegistry>]
    private static void ClearRegistry(ref TeamPopulationRegistry registry)
    {
        registry.PopulationLimit = 0;
        registry.CurrentPopulation = 0;
        registry.Planets.Clear();
    }

    [Query]
    [All<InTeam.AsAffiliate, ProductionAbility>]
    private static void CountPopulationLimit(
        in InTeam.AsAffiliate asAffiliate,
        in ProductionAbility productionAbility
    )
    {
        if (asAffiliate.Relationship is null)
            return;

        var team = asAffiliate.Relationship!.Value.Copy.Team;
        team.Get<TeamPopulationRegistry>().PopulationLimit += productionAbility.Population;
    }

    [Query]
    [All<InTeam.AsAffiliate, Colonizable>]
    private static void CountColonizedPlanets(Entity planet, in InTeam.AsAffiliate asAffiliate)
    {
        if (asAffiliate.Relationship is null)
            return;

        var team = asAffiliate.Relationship!.Value.Copy.Team;
        team.Get<TeamPopulationRegistry>().Planets.Add(planet);
    }

    [Query]
    [All<InTeam.AsAffiliate, PopulationCost>]
    private static void CountCurrentPopulation(
        in InTeam.AsAffiliate asAffiliate,
        in PopulationCost populationCost
    )
    {
        if (asAffiliate.Relationship is null)
            return;

        var team = asAffiliate.Relationship!.Value.Copy.Team;
        team.Get<TeamPopulationRegistry>().CurrentPopulation += populationCost.Value;
    }

    public void Update()
    {
        ClearRegistryQuery(world);
        CountPopulationLimitQuery(world);
        CountColonizedPlanetsQuery(world);
        CountCurrentPopulationQuery(world);
    }
}
