using Arch.Buffer;
using Arch.Core;
using Arch.Core.Extensions;
using Arch.System;
using Arch.System.SourceGenerator;
using OpenSolarMax.Ecs.Concept;
using OpenSolarMax.Ecs.Systems;
using OpenSolarMax.Game.Modding;
using OpenSolarMax.Mods.S2.Components;
using OpenSolarMax.Mods.S2.Concepts;

namespace OpenSolarMax.Mods.S2.Systems;

/// <summary>
/// 按视图的点选状态同步攻击范围圆环实体的存在性
/// </summary>
[LateUpdate]
[RenderSystem]
[ReadCurr(typeof(PointingStatus))]
[ReadCurr(typeof(PointedEntityAttackRangeRing.AsView))]
[DelayedCalc]
public sealed partial class SynchronizeAttackRangeRingPresenceSystem(
    World world,
    IConceptFactory factory
) : IDelayedCalcSystem
{
    [Query]
    [All<PointingStatus, PointedEntityAttackRangeRing.AsView>]
    private void SynchronizeAttackRangeRingPresence(
        Entity view,
        in PointingStatus pointing,
        in PointedEntityAttackRangeRing.AsView asView,
        [Data] CommandBuffer commandBuffer
    )
    {
        if (pointing.PointedEntity is not { } pointedEntity || !pointedEntity.Has<AttackRange>())
        {
            // 如果指向的天体为空或没有攻击范围，则清除所有的攻击范围圆环对象
            foreach (var relationship in asView.Relationships.Values)
                commandBuffer.Destroy(relationship.Ring);
            return;
        }

        // 遍历查找现有的攻击范围圆环实体，顺便清理多余的实体
        Entity? existingRing = null;
        foreach (var relationship in asView.Relationships.Values)
        {
            if (relationship.PointedEntity == pointedEntity && existingRing is null)
            {
                existingRing = relationship.Ring;
                continue;
            }

            commandBuffer.Destroy(relationship.Ring);
        }

        // 没有现存的攻击范围圆环实体则新建一个，外观由外观系统负责
        if (existingRing is null)
        {
            factory.Make(
                world,
                commandBuffer,
                ConceptNames.AttackRangeRing,
                new AttackRangeRingDescription { PointedEntity = pointedEntity, View = view }
            );
        }
    }

    public void Update(CommandBuffer commandBuffer) =>
        SynchronizeAttackRangeRingPresenceQuery(world, commandBuffer);
}
