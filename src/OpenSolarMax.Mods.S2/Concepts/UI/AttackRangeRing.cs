using Arch.Buffer;
using Arch.Core;
using Microsoft.Xna.Framework;
using OpenSolarMax.Game.Modding.Concept;
using OpenSolarMax.Mods.Common.Components;
using OpenSolarMax.Mods.Common.Concepts;
using OpenSolarMax.Mods.Common.Graphics;
using OpenSolarMax.Mods.S2.Components;

namespace OpenSolarMax.Mods.S2.Concepts;

public static partial class ConceptNames
{
    public const string AttackRangeRing = "AttackRangeRing";
}

/// <summary>
/// 攻击范围圆环实体定义
/// </summary>
[Define(ConceptNames.AttackRangeRing)]
public abstract class AttackRangeRingDefinition : IDefinition
{
    public static Signature Signature { get; } =
        new(
            typeof(Shape),
            typeof(ScreenTransform),
            typeof(PointedEntityAttackRangeRing.AsRing),
            typeof(Dependence.AsDependent),
            typeof(WorldToScreenProjection.AsTarget)
        );
}

[Describe(ConceptNames.AttackRangeRing)]
public class AttackRangeRingDescription : IDescription
{
    public required Entity PointedEntity { get; set; }
    public required Entity View { get; set; }
}

[Apply(ConceptNames.AttackRangeRing)]
public class AttackRangeRingApplier(IConceptFactory factory) : IApplier<AttackRangeRingDescription>
{
    public void Apply(CommandBuffer commandBuffer, Entity entity, AttackRangeRingDescription desc)
    {
        commandBuffer.Set(in entity, new Shape { Geometry = new Shape.Circle(Vector2.Zero, 0) });
        commandBuffer.Set(in entity, new ScreenTransform { Z = (int)GraphicsLayer.Interface - 2 });

        var world = World.Worlds[entity.WorldId];

        factory.Make(
            world,
            commandBuffer,
            ConceptNames.WorldToScreenProjection,
            new WorldToScreenProjectionDescription
            {
                Source = desc.PointedEntity,
                Target = entity,
                View = desc.View,
                ProjectRotation = false,
            }
        );

        factory.Make(
            world,
            commandBuffer,
            new DependenceDescription { Dependent = entity, Dependency = desc.PointedEntity }
        );

        factory.Make(
            world,
            commandBuffer,
            ConceptNames.PointedEntityAttackRangeRing,
            new PointedEntityAttackRangeRingDescription
            {
                PointedEntity = desc.PointedEntity,
                Ring = entity,
                View = desc.View,
            }
        );
    }
}
