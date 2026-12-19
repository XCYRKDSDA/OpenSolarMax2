using Arch.Buffer;
using Arch.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Xna.Framework;
using Nine.Assets;
using Nine.Graphics;
using OpenSolarMax.Ecs.Concept;
using OpenSolarMax.Ecs.Configuration;
using OpenSolarMax.Mods.Common.Components;
using OpenSolarMax.Mods.Common.Utils;
using OpenSolarMax.Mods.S2.Components;
using OpenSolarMax.Mods.S2.Utils;

namespace OpenSolarMax.Mods.S2.Concepts;

public static partial class ConceptNames
{
    public const string InfiniteZBarrier = "InfiniteZBarrier";
}

[Define(ConceptNames.InfiniteZBarrier)]
public abstract class InfiniteZBarrierDefinition : IDefinition
{
    public static Signature Signature { get; } =
        new(typeof(InfiniteZBarrier), typeof(BarrierMembers));
}

[Describe(ConceptNames.InfiniteZBarrier)]
public class InfiniteZBarrierDescription : IDescription
{
    public required Vector2[] Points { get; set; }

    public bool Closed { get; set; }
}

[Apply(ConceptNames.InfiniteZBarrier)]
public class InfiniteZBarrierApplier(
    IAssetsManager assets,
    IConceptFactory factory,
    [Section("applier:barrier")] IConfiguration configs
) : IApplier<InfiniteZBarrierDescription>
{
    private readonly Vector2 _barrierNodeTextureSize = new(
        configs.RequireValue<float>("node:size:x"),
        configs.RequireValue<float>("node:size:y")
    );

    private readonly float _barrierEdgeSpace = configs.RequireValue<float>("edge:space");

    private readonly Color _barrierEdgeColor = configs.RequireValue<Color>("edge:color");

    private readonly Vector2 _barrierEdgeTextureSize = new(
        configs.RequireValue<float>("edge:size:x"),
        configs.RequireValue<float>("edge:size:y")
    );

    private readonly TextureRegion _barrierNodeTexture = assets.Load<TextureRegion>(
        Content.Textures.SolarMax2_Atlas_json + ":BarrierNode"
    );

    private readonly TextureRegion _barrierEdgeTexture = assets.Load<TextureRegion>(
        Content.Textures.SolarMax2_Atlas_json + ":BarrierLine"
    );

    public void Apply(CommandBuffer commandBuffer, Entity entity, InfiniteZBarrierDescription desc)
    {
        BarrierPathUtils.ValidateNodeSpacing(desc.Points, _barrierNodeTextureSize);

        commandBuffer.Set(
            in entity,
            new InfiniteZBarrier() { Points = desc.Points, Closed = desc.Closed }
        );

        var nodes = new List<Entity>(desc.Points.Length);
        foreach (var point in desc.Points)
        {
            nodes.Add(
                factory.Make(
                    World.Worlds[entity.WorldId],
                    commandBuffer,
                    new DrawableDescription()
                    {
                        Transform = new AbsoluteTransformOptions()
                        {
                            Translation = TransformProjection.To3D(point),
                        },
                        Texture = _barrierNodeTexture,
                        Size = _barrierNodeTextureSize,
                    }
                )
            );
        }

        var edgeParts = new List<Entity>();
        var segmentCount = BarrierPathUtils.GetSegmentCount(desc.Points, desc.Closed);
        for (var i = 0; i < segmentCount; i++)
        {
            var (head, tail) = BarrierPathUtils.GetSegment(desc.Points, i);
            var vector = tail - head;
            var dir = Vector2.Normalize(vector);
            var edgeRot = TransformProjection.To3D(MathF.Atan2(vector.Y, vector.X));
            var dist = vector.Length();
            for (var d = _barrierEdgeSpace; d < dist; d += _barrierEdgeSpace)
            {
                edgeParts.Add(
                    factory.Make(
                        World.Worlds[entity.WorldId],
                        commandBuffer,
                        new DrawableDescription()
                        {
                            Transform = new AbsoluteTransformOptions()
                            {
                                Translation = TransformProjection.To3D(head + d * dir),
                                Rotation = edgeRot,
                            },
                            Texture = _barrierEdgeTexture,
                            Color = _barrierEdgeColor,
                            Size = _barrierEdgeTextureSize,
                            Blend = SpriteBlend.Additive,
                        }
                    )
                );
            }
        }

        commandBuffer.Set(in entity, new BarrierMembers(nodes.ToArray(), edgeParts.ToArray()));
    }
}
