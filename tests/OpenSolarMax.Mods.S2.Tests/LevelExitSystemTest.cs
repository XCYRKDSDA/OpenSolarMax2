// 关卡退出
//
// LevelExitSystem 根据关卡退出计时器决定是否退出关卡。
// 计时器到期的情况下，Finished 阶段进入 Exiting，并销毁到期计时器。
//
// 适用前提：世界恰好存在一个 LevelLifecycleState；计时器实体包含 LevelExitTimer。
//
// - LevelExitTimer.TimeLeft 小于或等于 TimeSpan.Zero 的计时器属于到期计时器。
// - 没有到期计时器的情况下，关卡生命周期阶段保持当前阶段，已存在的计时器保留。
// - 存在到期计时器的情况下，Finished 阶段进入 Exiting，其他阶段保持当前阶段，系统销毁到期计时器。

using Arch.Buffer;
using Arch.Core;
using Arch.Core.Extensions;
using OpenSolarMax.Ecs.Systems;
using OpenSolarMax.Game.Modding;
using OpenSolarMax.Mods.S2.Components;
using OpenSolarMax.Mods.S2.Systems;

namespace OpenSolarMax.Mods.S2.Tests;

public class LevelExitSystemTest
{
    public static TheoryData<string, LevelPhase, bool, bool, LevelPhase, int> Cases =>
        new()
        {
            {
                "加载阶段没有计时器的情况下保持当前阶段",
                LevelPhase.Loading,
                false,
                false,
                LevelPhase.Loading,
                0
            },
            {
                "游玩阶段没有计时器的情况下保持当前阶段",
                LevelPhase.Playing,
                false,
                false,
                LevelPhase.Playing,
                0
            },
            {
                "结束阶段没有计时器的情况下保持当前阶段",
                LevelPhase.Finished,
                false,
                false,
                LevelPhase.Finished,
                0
            },
            {
                "退出阶段没有计时器的情况下保持当前阶段",
                LevelPhase.Exiting,
                false,
                false,
                LevelPhase.Exiting,
                0
            },
            {
                "加载阶段存在到期计时器的情况下保持当前阶段",
                LevelPhase.Loading,
                true,
                true,
                LevelPhase.Loading,
                0
            },
            {
                "游玩阶段存在到期计时器的情况下保持当前阶段",
                LevelPhase.Playing,
                true,
                true,
                LevelPhase.Playing,
                0
            },
            {
                "结束阶段存在到期计时器的情况下进入 Exiting",
                LevelPhase.Finished,
                true,
                true,
                LevelPhase.Exiting,
                0
            },
            {
                "退出阶段存在到期计时器的情况下保持当前阶段",
                LevelPhase.Exiting,
                true,
                true,
                LevelPhase.Exiting,
                0
            },
            {
                "加载阶段在计时尚未归零的情况下保持当前阶段",
                LevelPhase.Loading,
                true,
                false,
                LevelPhase.Loading,
                1
            },
            {
                "游玩阶段在计时尚未归零的情况下保持当前阶段",
                LevelPhase.Playing,
                true,
                false,
                LevelPhase.Playing,
                1
            },
            {
                "结束阶段在计时尚未归零的情况下保持当前阶段",
                LevelPhase.Finished,
                true,
                false,
                LevelPhase.Finished,
                1
            },
            {
                "退出阶段在计时尚未归零的情况下保持当前阶段",
                LevelPhase.Exiting,
                true,
                false,
                LevelPhase.Exiting,
                1
            },
        };

    [Theory]
    [MemberData(nameof(Cases))]
    public void 按生命周期阶段与计时状态处理退出计时(
        string caseName,
        LevelPhase initialPhase,
        bool hasTimer,
        bool expired,
        LevelPhase expectedPhase,
        int expectedTimerCount
    )
    {
        _ = caseName;

        // 数据准备阶段，创建指定初始生命周期阶段与用例所需退出计时器，
        // 并准备被测系统与命令缓冲。
        var world = World.Create();
        var lifecycle = world.Create(new LevelLifecycleState { Phase = initialPhase });
        if (hasTimer)
            world.Create(new LevelExitTimer { TimeLeft = TimeSpan.FromSeconds(expired ? 0 : 1) });
        IDelayedCalcSystem system = new LevelExitSystem(world);
        var commandBuffer = new CommandBuffer();

        // 执行被测功能，调用一次退出计时处理，并回放命令缓冲。
        system.Update(commandBuffer);
        commandBuffer.Playback(world);

        var timerCount = 0;
        world.Query(
            new QueryDescription().WithAll<LevelExitTimer>(),
            (ref LevelExitTimer timer) => timerCount++
        );
        // 断言 LevelLifecycleState.Phase 等于用例预期。
        Assert.Equal(expectedPhase, lifecycle.Get<LevelLifecycleState>().Phase);
        // 断言 LevelExitTimer 数量等于用例预期。
        Assert.Equal(expectedTimerCount, timerCount);
    }
}
