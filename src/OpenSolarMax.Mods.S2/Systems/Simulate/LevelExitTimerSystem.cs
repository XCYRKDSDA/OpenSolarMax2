using Arch.Buffer;
using Arch.Core;
using Arch.System;
using Arch.System.SourceGenerator;
using OpenSolarMax.Ecs;
using OpenSolarMax.Ecs.Systems;
using OpenSolarMax.Game.Modding;
using OpenSolarMax.Mods.Common.Systems;
using OpenSolarMax.Mods.Common.Systems.Timing;
using OpenSolarMax.Mods.S2.Components;

namespace OpenSolarMax.Mods.S2.Systems;

[SimulateSystem, Update]
[Tick(typeof(LevelExitTimer))]
public sealed partial class LevelExitCountDownSystem(World world)
    : CountDownSystemBase<LevelExitTimer>(world) { }

[SimulateSystem, LateUpdate]
[ReadCurr(typeof(LevelExitTimer)), Calc(typeof(LevelLifecycleState)), DelayedCalc]
[ExecuteAfter(typeof(ApplyAnimationSystem), "默认动画系统优先执行", typeof(LevelLifecycleState))]
[ExecuteAfter(
    typeof(TriggerDilatorConversionSystem),
    "结局确认先于退出计时",
    typeof(LevelLifecycleState)
)]
[ExecuteAfter(typeof(DetectVictorySystem), "结局确认先于退出计时", typeof(LevelLifecycleState))]
public sealed partial class LevelExitSystem(World world) : IDelayedCalcSystem
{
    [Query]
    [All<LevelExitTimer>]
    private static void CollectExpired(
        Entity entity,
        in LevelExitTimer timer,
        [Data] List<Entity> expired
    )
    {
        if (timer.TimeLeft <= TimeSpan.Zero)
            expired.Add(entity);
    }

    public void Update(CommandBuffer commandBuffer)
    {
        var expired = new List<Entity>();
        CollectExpiredQuery(world, expired);
        if (expired.Count == 0)
            return;

        // 计时结束，关卡进入退出阶段
        world.Query(
            new QueryDescription().WithAll<LevelLifecycleState>(),
            (ref LevelLifecycleState state) =>
            {
                if (state.Phase == LevelPhase.Finished)
                    state.Phase = LevelPhase.Exiting;
            }
        );

        foreach (var entity in expired)
            commandBuffer.Destroy(entity);
    }
}
