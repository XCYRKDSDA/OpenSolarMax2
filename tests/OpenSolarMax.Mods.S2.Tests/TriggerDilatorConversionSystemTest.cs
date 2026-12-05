// dilator 转化触发
//
// TriggerDilatorConversionSystem 在 Playing 阶段判断是否触发 dilator 转化。
// 系统根据视图通关状态和 dilator 状态决定是否创建 DilatorConversion。
//
// 适用前提：世界恰好存在一个 LevelLifecycleState；如果存在转化 dilator，该实体包含 DilatorConversionConfig、ConvertingDilatorState 与 AbsoluteTransform；
// 视图包含 ViewTag 和 LevelClearState。
//
// - 符合条件的 dilator 的 ConvertingDilatorState.Triggered 等于 false，并通过 InTeam.AsAffiliate 关联阵营。
// - Playing 阶段所有视图的 LevelClearState.Status 均为 NotCleared，且存在符合条件的 dilator 的情况下，系统创建一个 DilatorConversion，把该 dilator 的 ConvertingDilatorState.Triggered 设置为 true，把所有视图的 LevelClearState.Status 设置为 Cleared，并把 LevelLifecycleState.Phase 改为 Finished。
// - 其他情况下，所有 dilator 的 ConvertingDilatorState.Triggered、所有视图的 LevelClearState.Status 与 LevelLifecycleState.Phase 保持不变。

using Arch.Buffer;
using Arch.Core;
using Arch.Core.Extensions;
using OpenSolarMax.Ecs.Systems;
using OpenSolarMax.Game.Modding;
using OpenSolarMax.Game.Modding.UI;
using OpenSolarMax.Mods.Common.Components;
using OpenSolarMax.Mods.S2.Components;
using OpenSolarMax.Mods.S2.Concepts;
using OpenSolarMax.Mods.S2.Systems;
using OpenSolarMax.Mods.TestFixtures;

namespace OpenSolarMax.Mods.S2.Tests;

public class TriggerDilatorConversionSystemTest
{
    public enum DilatorScenario
    {
        Eligible,
        SettledClearedView,
        SettledFailedView,
        AlreadyTriggered,
        Unaffiliated,
        Absent,
    }

    public static TheoryData<
        string,
        DilatorScenario,
        LevelPhase,
        bool,
        int,
        ClearStatus,
        LevelPhase
    > Cases =>
        new()
        {
            {
                "加载阶段保持当前状态",
                DilatorScenario.Eligible,
                LevelPhase.Loading,
                false,
                0,
                ClearStatus.NotCleared,
                LevelPhase.Loading
            },
            {
                "加载阶段 dilator 已经触发的情况下保持当前状态",
                DilatorScenario.AlreadyTriggered,
                LevelPhase.Loading,
                true,
                0,
                ClearStatus.NotCleared,
                LevelPhase.Loading
            },
            {
                "加载阶段视图已经通关的情况下保持当前状态",
                DilatorScenario.SettledClearedView,
                LevelPhase.Loading,
                false,
                0,
                ClearStatus.Cleared,
                LevelPhase.Loading
            },
            {
                "加载阶段视图已经失败的情况下保持当前状态",
                DilatorScenario.SettledFailedView,
                LevelPhase.Loading,
                false,
                0,
                ClearStatus.Failed,
                LevelPhase.Loading
            },
            {
                "游玩阶段触发转化并进入 Finished",
                DilatorScenario.Eligible,
                LevelPhase.Playing,
                true,
                1,
                ClearStatus.Cleared,
                LevelPhase.Finished
            },
            {
                "结束阶段保持当前状态",
                DilatorScenario.Eligible,
                LevelPhase.Finished,
                false,
                0,
                ClearStatus.NotCleared,
                LevelPhase.Finished
            },
            {
                "结束阶段 dilator 已经触发的情况下保持当前状态",
                DilatorScenario.AlreadyTriggered,
                LevelPhase.Finished,
                true,
                0,
                ClearStatus.NotCleared,
                LevelPhase.Finished
            },
            {
                "结束阶段视图已经通关的情况下保持当前状态",
                DilatorScenario.SettledClearedView,
                LevelPhase.Finished,
                false,
                0,
                ClearStatus.Cleared,
                LevelPhase.Finished
            },
            {
                "结束阶段视图已经失败的情况下保持当前状态",
                DilatorScenario.SettledFailedView,
                LevelPhase.Finished,
                false,
                0,
                ClearStatus.Failed,
                LevelPhase.Finished
            },
            {
                "退出阶段保持当前状态",
                DilatorScenario.Eligible,
                LevelPhase.Exiting,
                false,
                0,
                ClearStatus.NotCleared,
                LevelPhase.Exiting
            },
            {
                "退出阶段 dilator 已经触发的情况下保持当前状态",
                DilatorScenario.AlreadyTriggered,
                LevelPhase.Exiting,
                true,
                0,
                ClearStatus.NotCleared,
                LevelPhase.Exiting
            },
            {
                "退出阶段视图已经通关的情况下保持当前状态",
                DilatorScenario.SettledClearedView,
                LevelPhase.Exiting,
                false,
                0,
                ClearStatus.Cleared,
                LevelPhase.Exiting
            },
            {
                "退出阶段视图已经失败的情况下保持当前状态",
                DilatorScenario.SettledFailedView,
                LevelPhase.Exiting,
                false,
                0,
                ClearStatus.Failed,
                LevelPhase.Exiting
            },
            {
                "游玩阶段视图已经通关的情况下保持当前状态",
                DilatorScenario.SettledClearedView,
                LevelPhase.Playing,
                false,
                0,
                ClearStatus.Cleared,
                LevelPhase.Playing
            },
            {
                "游玩阶段视图已经失败的情况下保持当前状态",
                DilatorScenario.SettledFailedView,
                LevelPhase.Playing,
                false,
                0,
                ClearStatus.Failed,
                LevelPhase.Playing
            },
            {
                "游玩阶段 dilator 已经触发的情况下保持当前状态",
                DilatorScenario.AlreadyTriggered,
                LevelPhase.Playing,
                true,
                0,
                ClearStatus.NotCleared,
                LevelPhase.Playing
            },
            {
                "游玩阶段 dilator 没有阵营归属的情况下保持当前状态",
                DilatorScenario.Unaffiliated,
                LevelPhase.Playing,
                false,
                0,
                ClearStatus.NotCleared,
                LevelPhase.Playing
            },
            {
                "游玩阶段没有符合条件 dilator 的情况下保持当前状态",
                DilatorScenario.Absent,
                LevelPhase.Playing,
                false,
                0,
                ClearStatus.NotCleared,
                LevelPhase.Playing
            },
        };

    [Theory]
    [MemberData(nameof(Cases))]
    public void 按生命周期阶段与转化条件触发dilator转化(
        string caseName,
        DilatorScenario scenario,
        LevelPhase initialPhase,
        bool expectedTriggered,
        int expectedConversionCount,
        ClearStatus expectedClearStatus,
        LevelPhase expectedPhase
    )
    {
        _ = caseName;

        // 数据准备阶段，创建指定生命周期阶段、用例所需 dilator 与视图，
        // 并准备用于记录概念创建调用的 RecordingConceptFactory、被测系统与命令缓冲。
        var world = World.Create();
        var lifecycle = world.Create(new LevelLifecycleState { Phase = initialPhase });
        var team = world.Create();
        var viewStatus = scenario switch
        {
            DilatorScenario.SettledClearedView => ClearStatus.Cleared,
            DilatorScenario.SettledFailedView => ClearStatus.Failed,
            _ => ClearStatus.NotCleared,
        };
        var view = world.Create();
        view.Add(new ViewTag(), new LevelClearState { Status = viewStatus });
        var dilator = Entity.Null;
        if (scenario != DilatorScenario.Absent)
        {
            dilator = world.Create();
            var affiliation = new InTeam.AsAffiliate();
            if (scenario != DilatorScenario.Unaffiliated)
                affiliation.Relationship = (team, new InTeam(team, dilator));
            dilator.Add(
                new DilatorConversionConfig
                {
                    ConversionTeam = team,
                    ConversionSpeed = 1,
                    ExitDelay = TimeSpan.FromSeconds(1),
                },
                new ConvertingDilatorState
                {
                    Triggered = scenario == DilatorScenario.AlreadyTriggered,
                },
                affiliation,
                new AbsoluteTransform()
            );
        }
        var factory = new RecordingConceptFactory();
        IDelayedCalcSystem system = new TriggerDilatorConversionSystem(world, factory);
        var commandBuffer = new CommandBuffer();

        // 执行被测功能，在当前生命周期阶段调用一次 dilator 转化触发处理，并回放命令缓冲。
        system.Update(commandBuffer);
        commandBuffer.Playback(world);

        var conversionCount = factory.Calls.Count(c =>
            c.Key == ConceptNames.DilatorConversion && c.Description is DilatorConversionDescription
        );
        // 断言 dilator 存在的情况下，dilator 的 ConvertingDilatorState.Triggered 等于用例预期。
        if (dilator != Entity.Null)
            Assert.Equal(expectedTriggered, dilator.Get<ConvertingDilatorState>().Triggered);
        // 断言 DilatorConversion 创建次数等于用例预期。
        Assert.Equal(expectedConversionCount, conversionCount);
        // 断言视图的 LevelClearState.Status 等于用例预期。
        Assert.Equal(expectedClearStatus, view.Get<LevelClearState>().Status);
        // 断言 LevelLifecycleState.Phase 等于用例预期。
        Assert.Equal(expectedPhase, lifecycle.Get<LevelLifecycleState>().Phase);
    }
}
