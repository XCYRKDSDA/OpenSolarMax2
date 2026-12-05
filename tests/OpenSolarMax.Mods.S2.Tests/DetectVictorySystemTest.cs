// 获胜判定
//
// DetectVictorySystem 在关卡游玩阶段判断唯一存活阵营是否获胜。
// 系统根据阵营人口确定存活阵营，根据殖民节点归属判断该阵营是否满足获胜条件。
//
// 适用前提：世界恰好存在一个 LevelLifecycleState；参与判定的阵营包含
// TeamPopulationRegistry、Victory 和 InTeam.AsTeam；殖民节点包含 Colonizable 和
// ColonizationState；require_all_planets 配置项存在。
//
// - 殖民状态为 Finished 的节点使用 ColonizationState.Team 判定归属；
// 殖民状态为 Destroyed 的节点视为没有阵营归属；其他殖民状态使用
// InTeam.AsAffiliate 关联的阵营。
// - Playing 阶段存在唯一存活阵营且所有殖民节点均归属该阵营的情况下，
// 系统把该阵营的 Victory.HasWon 设置为 true，并把 LevelLifecycleState.Phase 改为 Finished。
// - Playing 阶段存在唯一存活阵营、require_all_planets=false，
// 且存在没有阵营归属的殖民节点的情况下，系统把该阵营的 Victory.HasWon 设置为 true，
// 并把 LevelLifecycleState.Phase 改为 Finished；require_all_planets=true 的情况下，
// 所有阵营的 Victory.HasWon 与 LevelLifecycleState.Phase 保持不变。
// - 其他情况下，所有阵营的 Victory.HasWon 与 LevelLifecycleState.Phase 保持不变。

using System.Collections.Generic;
using Arch.Core;
using Arch.Core.Extensions;
using Microsoft.Extensions.Configuration;
using OpenSolarMax.Ecs.Systems;
using OpenSolarMax.Game.Modding;
using OpenSolarMax.Mods.Common.Components;
using OpenSolarMax.Mods.S2.Components;
using OpenSolarMax.Mods.S2.Systems;

namespace OpenSolarMax.Mods.S2.Tests;

public class DetectVictorySystemTest
{
    public enum VictoryScenario
    {
        SingleTeamOwnedPlanet,
        SingleTeamNoPlanet,
        SingleTeamNeutralPlanet,
        SingleTeamDestroyedPlanet,
        SingleTeamEnemyPlanet,
        SingleTeamAffiliatedWinnerPlanet,
        SingleTeamAffiliatedEnemyPlanet,
        AlreadyWon,
        NoSurvivingTeam,
        MultipleSurvivingTeams,
    }

    public static TheoryData<string, VictoryScenario, LevelPhase, bool, bool, LevelPhase> Cases =>
        new()
        {
            {
                "加载阶段保持当前状态",
                VictoryScenario.SingleTeamOwnedPlanet,
                LevelPhase.Loading,
                false,
                false,
                LevelPhase.Loading
            },
            {
                "加载阶段已有获胜状态的情况下保持当前状态",
                VictoryScenario.AlreadyWon,
                LevelPhase.Loading,
                false,
                true,
                LevelPhase.Loading
            },
            {
                "游玩阶段判定获胜并进入 Finished",
                VictoryScenario.SingleTeamOwnedPlanet,
                LevelPhase.Playing,
                false,
                true,
                LevelPhase.Finished
            },
            {
                "结束阶段保持当前状态",
                VictoryScenario.SingleTeamOwnedPlanet,
                LevelPhase.Finished,
                false,
                false,
                LevelPhase.Finished
            },
            {
                "结束阶段已有获胜状态的情况下保持当前状态",
                VictoryScenario.AlreadyWon,
                LevelPhase.Finished,
                false,
                true,
                LevelPhase.Finished
            },
            {
                "退出阶段保持当前状态",
                VictoryScenario.SingleTeamOwnedPlanet,
                LevelPhase.Exiting,
                false,
                false,
                LevelPhase.Exiting
            },
            {
                "退出阶段已有获胜状态的情况下保持当前状态",
                VictoryScenario.AlreadyWon,
                LevelPhase.Exiting,
                false,
                true,
                LevelPhase.Exiting
            },
            {
                "游玩阶段已有获胜状态的情况下保持当前状态",
                VictoryScenario.AlreadyWon,
                LevelPhase.Playing,
                false,
                true,
                LevelPhase.Playing
            },
            {
                "游玩阶段没有殖民节点的情况下判定获胜",
                VictoryScenario.SingleTeamNoPlanet,
                LevelPhase.Playing,
                false,
                true,
                LevelPhase.Finished
            },
            {
                "游玩阶段要求所有星球且没有殖民节点的情况下判定获胜",
                VictoryScenario.SingleTeamNoPlanet,
                LevelPhase.Playing,
                true,
                true,
                LevelPhase.Finished
            },
            {
                "游玩阶段存在没有阵营归属的殖民节点且 require_all_planets=false 的情况下判定获胜",
                VictoryScenario.SingleTeamNeutralPlanet,
                LevelPhase.Playing,
                false,
                true,
                LevelPhase.Finished
            },
            {
                "游玩阶段存在没有阵营归属的殖民节点且 require_all_planets=true 的情况下保持当前状态",
                VictoryScenario.SingleTeamNeutralPlanet,
                LevelPhase.Playing,
                true,
                false,
                LevelPhase.Playing
            },
            {
                "游玩阶段存在 Destroyed 殖民节点且 require_all_planets=false 的情况下判定获胜",
                VictoryScenario.SingleTeamDestroyedPlanet,
                LevelPhase.Playing,
                false,
                true,
                LevelPhase.Finished
            },
            {
                "游玩阶段存在 Destroyed 殖民节点且 require_all_planets=true 的情况下保持当前状态",
                VictoryScenario.SingleTeamDestroyedPlanet,
                LevelPhase.Playing,
                true,
                false,
                LevelPhase.Playing
            },
            {
                "游玩阶段存在其他阵营殖民节点的情况下保持当前状态",
                VictoryScenario.SingleTeamEnemyPlanet,
                LevelPhase.Playing,
                false,
                false,
                LevelPhase.Playing
            },
            {
                "游玩阶段存在通过阵营归属关联目标阵营的殖民节点的情况下判定获胜",
                VictoryScenario.SingleTeamAffiliatedWinnerPlanet,
                LevelPhase.Playing,
                false,
                true,
                LevelPhase.Finished
            },
            {
                "游玩阶段存在通过阵营归属关联的其他殖民节点的情况下保持当前状态",
                VictoryScenario.SingleTeamAffiliatedEnemyPlanet,
                LevelPhase.Playing,
                false,
                false,
                LevelPhase.Playing
            },
            {
                "游玩阶段没有存活阵营的情况下保持当前状态",
                VictoryScenario.NoSurvivingTeam,
                LevelPhase.Playing,
                false,
                false,
                LevelPhase.Playing
            },
            {
                "游玩阶段存在多个存活阵营的情况下保持当前状态",
                VictoryScenario.MultipleSurvivingTeams,
                LevelPhase.Playing,
                false,
                false,
                LevelPhase.Playing
            },
        };

    private static Entity CreateTeam(World world, int population, bool hasWon = false)
    {
        var team = world.Create();
        team.Add(
            new InTeam.AsTeam(),
            new TeamPopulationRegistry { CurrentPopulation = population },
            new Victory { HasWon = hasWon }
        );
        return team;
    }

    private static Entity CreatePlanet(
        World world,
        Entity? owner,
        ColonizationEvent colonizationEvent,
        float progress
    )
    {
        var planet = world.Create();
        var affiliation = new InTeam.AsAffiliate();
        if (owner.HasValue)
            affiliation.Relationship = (owner.Value, new InTeam(owner.Value, planet));
        planet.Add(
            new Colonizable { Volume = 1 },
            new ColonizationState
            {
                Team = owner ?? Entity.Null,
                Progress = progress,
                Event = colonizationEvent,
            },
            affiliation
        );
        return planet;
    }

    private static Entity CreateAffiliatedPlanet(World world, Entity owner)
    {
        var planet = world.Create();
        planet.Add(
            new Colonizable { Volume = 1 },
            new ColonizationState
            {
                Team = Entity.Null,
                Progress = 0,
                Event = ColonizationEvent.Idle,
            },
            new InTeam.AsAffiliate { Relationship = (owner, new InTeam(owner, planet)) }
        );
        return planet;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void 按生命周期阶段与殖民节点条件判定获胜(
        string caseName,
        VictoryScenario scenario,
        LevelPhase initialPhase,
        bool requireAllPlanets,
        bool expectedVictory,
        LevelPhase expectedPhase
    )
    {
        _ = caseName;

        // 数据准备阶段，创建指定初始生命周期阶段、用例所需存活阵营与殖民节点，
        // 并设置 require_all_planets 配置项。
        var world = World.Create();
        var lifecycle = world.Create(new LevelLifecycleState { Phase = initialPhase });
        var team = CreateTeam(
            world,
            scenario == VictoryScenario.NoSurvivingTeam ? 0 : 1,
            scenario == VictoryScenario.AlreadyWon
        );
        var otherTeams = new List<Entity>();
        if (scenario == VictoryScenario.MultipleSurvivingTeams)
            otherTeams.Add(CreateTeam(world, 1));
        switch (scenario)
        {
            case VictoryScenario.SingleTeamOwnedPlanet:
            case VictoryScenario.AlreadyWon:
                CreatePlanet(world, team, ColonizationEvent.Finished, 1);
                break;
            case VictoryScenario.SingleTeamNeutralPlanet:
                CreatePlanet(world, team, ColonizationEvent.Finished, 1);
                CreatePlanet(world, null, ColonizationEvent.Idle, 0);
                break;
            case VictoryScenario.SingleTeamDestroyedPlanet:
                CreatePlanet(world, team, ColonizationEvent.Finished, 1);
                CreatePlanet(world, null, ColonizationEvent.Destroyed, 0);
                break;
            case VictoryScenario.SingleTeamEnemyPlanet:
                CreatePlanet(world, team, ColonizationEvent.Finished, 1);
                var enemyTeam = CreateTeam(world, 0);
                otherTeams.Add(enemyTeam);
                CreatePlanet(world, enemyTeam, ColonizationEvent.Finished, 1);
                break;
            case VictoryScenario.SingleTeamAffiliatedWinnerPlanet:
                CreateAffiliatedPlanet(world, team);
                break;
            case VictoryScenario.SingleTeamAffiliatedEnemyPlanet:
                var affiliatedEnemyTeam = CreateTeam(world, 0);
                otherTeams.Add(affiliatedEnemyTeam);
                CreateAffiliatedPlanet(world, affiliatedEnemyTeam);
                break;
        }
        var configs = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["require_all_planets"] = requireAllPlanets ? "true" : "false",
                }
            )
            .Build();
        ICalcSystem system = new DetectVictorySystem(world, configs);

        // 执行被测功能，在当前生命周期阶段执行一次获胜判定逻辑。
        system.Update();

        // 断言目标阵营的 Victory.HasWon 等于用例预期。
        Assert.Equal(expectedVictory, team.Get<Victory>().HasWon);
        // 断言其他阵营的 Victory.HasWon 均等于 false。
        foreach (var otherTeam in otherTeams)
            Assert.False(otherTeam.Get<Victory>().HasWon);
        // 断言 LevelLifecycleState.Phase 等于用例预期。
        Assert.Equal(expectedPhase, lifecycle.Get<LevelLifecycleState>().Phase);
    }
}
