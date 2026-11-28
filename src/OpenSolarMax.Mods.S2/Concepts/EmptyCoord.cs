using Arch.Buffer;
using Arch.Core;
using OneOf;
using OpenSolarMax.Ecs;
using OpenSolarMax.Ecs.Concept;
using OpenSolarMax.Ecs.Systems;
using OpenSolarMax.Game.Modding;

namespace OpenSolarMax.Mods.S2.Concepts;

public static partial class ConceptNames
{
    public const string EmptyCoord = "EmptyCoord";
}

[Define(ConceptNames.EmptyCoord), BothForGameplayAndPreview]
public abstract class EmptyCoordDefinition : IDefinition
{
    public static Signature Signature { get; } =
        DependencyCapableDefinition.Signature + TransformableDefinition.Signature;
}

// 1. 接口的需求来自使用方。接口希望选项平铺，

[Describe(ConceptNames.EmptyCoord), BothForGameplayAndPreview]
public class EmptyCoordDescription : IDescription
{
    public OneOf<
        AbsoluteTransformOptions,
        RelativeTransformOptions,
        RevolutionOptions
    > Transform { get; set; } = new AbsoluteTransformOptions();
}

[Apply(ConceptNames.EmptyCoord), BothForGameplayAndPreview]
public class EmptyCoordApplier(IConceptFactory factory) : IApplier<EmptyCoordDescription>
{
    private readonly TransformableApplier _transformableApplier = new(factory);

    public void Apply(CommandBuffer commandBuffer, Entity entity, EmptyCoordDescription desc)
    {
        // 设置位姿
        _transformableApplier.Apply(
            commandBuffer,
            entity,
            new TransformableDescription() { Transform = desc.Transform }
        );
    }
}
