using Arch.Buffer;
using Arch.Core;
using Microsoft.Xna.Framework;
using OpenSolarMax.Ecs;
using OpenSolarMax.Ecs.Concept;
using OpenSolarMax.Ecs.Systems;
using OpenSolarMax.Game.Modding;
using OpenSolarMax.Mods.Common.Components;

namespace OpenSolarMax.Mods.S2.Concepts;

public static partial class ConceptNames
{
    public const string RelativeTransform = "RelativeTransform";
}

[Define(ConceptNames.RelativeTransform), BothForGameplayAndPreview]
public abstract class RelativeTransformDefinition : IDefinition
{
    public static Signature Signature { get; } =
        new(typeof(TreeRelationship<RelativeTransform>), typeof(RelativeTransform));
}

[Describe(ConceptNames.RelativeTransform), BothForGameplayAndPreview]
public class RelativeTransformDescription : IDescription
{
    public required Entity Parent { get; set; }

    public required Entity Child { get; set; }

    public Vector3 Translation { get; set; } = Vector3.Zero;

    public Quaternion Rotation { get; set; } = Quaternion.Identity;
}

[Apply(ConceptNames.RelativeTransform), BothForGameplayAndPreview]
public class RelativeTransformApplier : IApplier<RelativeTransformDescription>
{
    public void Apply(CommandBuffer commandBuffer, Entity entity, RelativeTransformDescription desc)
    {
        commandBuffer.Set(
            in entity,
            new TreeRelationship<RelativeTransform>(desc.Parent, desc.Child)
        );
        commandBuffer.Set(in entity, new RelativeTransform(desc.Translation, desc.Rotation));
    }
}
