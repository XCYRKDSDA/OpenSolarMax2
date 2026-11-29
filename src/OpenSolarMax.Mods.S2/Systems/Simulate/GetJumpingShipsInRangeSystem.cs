using System.Diagnostics;
using Arch.Core;
using Arch.System;
using Arch.System.SourceGenerator;
using OpenSolarMax.Ecs;
using OpenSolarMax.Ecs.Systems;
using OpenSolarMax.Game.Modding;
using OpenSolarMax.Mods.Common.Components;
using OpenSolarMax.Mods.Common.Systems;
using OpenSolarMax.Mods.Common.Utils;
using OpenSolarMax.Mods.S2.Components;

namespace OpenSolarMax.Mods.S2.Systems;

[SimulateSystem, LateUpdate]
[
    ReadCurr(typeof(InTeam.AsAffiliate)),
    ReadCurr(typeof(JumpingStatus)),
    ReadCurr(typeof(AbsoluteTransform)),
    ReadCurr(typeof(AttackRange)),
    Calc(typeof(InAttackRangeShipsRegistry))
]
[ExecuteAfter(
    typeof(ApplyAnimationSystem),
    "默认动画系统优先执行",
    typeof(InAttackRangeShipsRegistry)
)]
public sealed partial class GetJumpingShipsInRangeSystem(World world) : ICalcSystem
{
    [Query]
    [All<InTeam.AsAffiliate, JumpingStatus, AbsoluteTransform>]
    private static void GetJumpingShipsInRangeForCertainEntity(
        Entity entity,
        in InTeam.AsAffiliate asAffiliate,
        in JumpingStatus jumpingStatus,
        in AbsoluteTransform shipPose,
        [Data] in AbsoluteTransform planetPose,
        [Data] in float range,
        [Data] in Registry<Entity, (Entity Ship, float Distance)> result
    )
    {
        if (jumpingStatus.State == JumpingState.Idle)
            return;

        // 矩形判断，减少计算量
        var diffX = shipPose.Translation.X - planetPose.Translation.X;
        var diffY = shipPose.Translation.Y - planetPose.Translation.Y;
        if (diffX > range || diffX < -range || diffY > range || diffY < -range)
            return;

        // 距离判断
        var distance = MathF.Sqrt(diffX * diffX + diffY * diffY);
        if (distance > range)
            return;

        Debug.Assert(asAffiliate.Relationship is not null);
        result[asAffiliate.Relationship.Value.Copy.Team].Add((entity, distance));
    }

    [Query]
    [All<InAttackRangeShipsRegistry, AttackRange, AbsoluteTransform>]
    private void GetJumpingShipsInRange(
        ref InAttackRangeShipsRegistry registry,
        in AttackRange attackRange,
        in AbsoluteTransform pose
    )
    {
        foreach (var (_, pairs) in registry.Ships)
            pairs.Clear();
        GetJumpingShipsInRangeForCertainEntityQuery(
            world,
            in pose,
            in attackRange.Range,
            registry.Ships
        );
        foreach (var (_, pairs) in registry.Ships)
            pairs.Sort((p1, p2) => p1.Item2.CompareTo(p2.Item2));
    }

    public void Update() => GetJumpingShipsInRangeQuery(world);
}
