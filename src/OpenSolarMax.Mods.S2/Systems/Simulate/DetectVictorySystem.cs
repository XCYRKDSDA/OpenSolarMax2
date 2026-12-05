using Arch.Core;
using Arch.Core.Extensions;
using Arch.System;
using Arch.System.SourceGenerator;
using Microsoft.Extensions.Configuration;
using OpenSolarMax.Ecs;
using OpenSolarMax.Ecs.Configuration;
using OpenSolarMax.Ecs.Systems;
using OpenSolarMax.Game.Modding;
using OpenSolarMax.Mods.Common.Components;
using OpenSolarMax.Mods.Common.Systems;
using OpenSolarMax.Mods.S2.Components;

namespace OpenSolarMax.Mods.S2.Systems;

[SimulateSystem, LateUpdate]
[
    ReadCurr(typeof(TeamPopulationRegistry)),
    ReadCurr(typeof(InTeam.AsTeam)),
    ReadCurr(typeof(InTeam.AsAffiliate)),
    ReadCurr(typeof(Colonizable)),
    ReadCurr(typeof(ColonizationState)),
    Calc(typeof(Victory)),
    Calc(typeof(LevelLifecycleState))
]
[ExecuteAfter(
    typeof(ApplyAnimationSystem),
    "默认动画系统优先执行",
    typeof(Victory),
    typeof(LevelLifecycleState)
)]
[ExecuteAfter(
    typeof(TriggerDilatorConversionSystem),
    "转化结局优先于默认胜利判定",
    typeof(LevelLifecycleState)
)]
public sealed partial class DetectVictorySystem(
    World world,
    [Section("systems:victory")] IConfiguration configs
) : ICalcSystem
{
    private readonly bool _requireAllPlanets = configs.GetValue<bool>("require_all_planets");

    [Query]
    [All<InTeam.AsTeam, Victory>]
    private static void CheckVictoryAlreadyDetected(ref Victory victory, [Data] ref bool hasVictory)
    {
        if (victory.HasWon)
            hasVictory = true;
    }

    [Query]
    [All<InTeam.AsTeam, TeamPopulationRegistry>]
    private static void FindSurvivingTeams(
        Entity team,
        in TeamPopulationRegistry registry,
        [Data] List<Entity> survivingTeams
    )
    {
        if (registry.CurrentPopulation > 0)
            survivingTeams.Add(team);
    }

    [Query]
    [All<InTeam.AsAffiliate, Colonizable, ColonizationState>]
    private void FindEnemyNodes(
        Entity _, // Arch.System.SourceGenerators 对 [Data] Entity 支持有问题，此处强行占位
        in InTeam.AsAffiliate affiliation,
        ref ColonizationState state,
        [Data] Entity winnerTeam,
        [Data] List<Entity> enemyNodes
    )
    {
        var settledTeam = state.Event switch
        {
            ColonizationEvent.Finished => state.Team,
            ColonizationEvent.Destroyed => null,
            _ => affiliation.Relationship?.Copy.Team,
        };

        if (settledTeam is null)
        {
            if (_requireAllPlanets)
                enemyNodes.Add(Entity.Null);
            return;
        }

        if (settledTeam.Value != winnerTeam)
            enemyNodes.Add(settledTeam.Value);
    }

    public void Update()
    {
        // 只在关卡的 Playing 阶段执行操作
        var isPlaying = false;
        world.Query(
            new QueryDescription().WithAll<LevelLifecycleState>(),
            (ref LevelLifecycleState state) => isPlaying = state.Phase == LevelPhase.Playing
        );
        if (!isPlaying)
            return;

        var hasVictory = false;
        CheckVictoryAlreadyDetectedQuery(world, ref hasVictory);
        if (hasVictory)
            return;

        var survivingTeams = new List<Entity>();
        FindSurvivingTeamsQuery(world, survivingTeams);

        if (survivingTeams.Count != 1)
            return;

        var winner = survivingTeams[0];
        var enemyNodes = new List<Entity>();
        FindEnemyNodesQuery(world, winner, enemyNodes);
        if (enemyNodes.Count > 0)
            return;

        winner.Get<Victory>().HasWon = true;
        world.Set(
            new QueryDescription().WithAll<LevelLifecycleState>(),
            new LevelLifecycleState { Phase = LevelPhase.Finished }
        );
    }
}
