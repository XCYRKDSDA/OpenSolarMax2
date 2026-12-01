using Arch.Core;
using OpenSolarMax.Mods.Common.SourceGenerators;

namespace OpenSolarMax.Mods.S2.Components;

/// <summary>
/// 被点选实体与攻击范围圆环的关系
/// </summary>
[Relationship(generateConcept: true)]
public readonly partial struct PointedEntityAttackRangeRing(
    Entity pointedEntity,
    Entity ring,
    Entity view
)
{
    /// <summary>
    /// 被点选实体。非独占：同一实体可以在多个视图中被悬停。
    /// </summary>
    [Participant(exclusive: false)]
    public readonly Entity PointedEntity = pointedEntity;

    /// <summary>
    /// 攻击范围圆环实体。独占：一个圆环只属于一个被点选实体。
    /// </summary>
    [Participant]
    public readonly Entity Ring = ring;

    /// <summary>
    /// 所属视图。非独占：一个视图同一时刻只有一个攻击范围圆环。
    /// </summary>
    [Participant(exclusive: false)]
    public readonly Entity View = view;
}
