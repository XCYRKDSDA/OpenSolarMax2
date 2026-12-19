using Arch.Buffer;
using Arch.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Xna.Framework;
using Nine.Assets;
using Nine.Graphics;
using OpenSolarMax.Ecs;
using OpenSolarMax.Ecs.Concept;
using OpenSolarMax.Ecs.Configuration;
using OpenSolarMax.Ecs.Systems;
using OpenSolarMax.Game.Modding;
using OpenSolarMax.Mods.Common.Components;
using OpenSolarMax.Mods.Common.Utils;
using OpenSolarMax.Mods.S2.Components;
using OpenSolarMax.Mods.S2.Utils;

namespace OpenSolarMax.Mods.S2.Concepts;

public static partial class ConceptNames
{
    public const string BarrierPreview = "BarrierPreview";
}

[Define(ConceptNames.BarrierPreview), OnlyForPreview]
public abstract class BarrierPreviewDefinition : IDefinition
{
    public static Signature Signature { get; } = new(typeof(BarrierMembers));
}

[Describe(ConceptNames.BarrierPreview), OnlyForPreview]
public class BarrierPreviewDescription : IDescription
{
    public required Vector2[] Points { get; set; }

    public bool Closed { get; set; }
}

[Apply(ConceptNames.BarrierPreview), OnlyForPreview]
public class BarrierPreviewApplier(
    IAssetsManager assets,
    IConceptFactory factory,
    [Section("applier:barrier")] IConfiguration configs
) : IApplier<BarrierPreviewDescription>
{
    private readonly Vector2 _barrierNodeTextureSize = new(
        configs.RequireValue<float>("node:size:x"),
        configs.RequireValue<float>("node:size:y")
    );

    private readonly Color _barrierEdgeColor = configs.RequireValue<Color>("edge:color");

    private readonly float _barrierEdgeWidth = configs.RequireValue<float>("edge:preview:width");

    private readonly TextureRegion _barrierNodeShape = assets.Load<TextureRegion>(
        Content.Textures.SolarMax2_Atlas_json + ":BarrierShape"
    );

    private readonly TextureRegion _barrierEdgePixel = assets.Load<TextureRegion>(
        Game.Content.Textures.Pixel_json + ":AtCenter"
    );

    public void Apply(CommandBuffer commandBuffer, Entity entity, BarrierPreviewDescription desc)
    {
        BarrierPathUtils.ValidateNodeSpacing(desc.Points, _barrierNodeTextureSize);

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
                        Texture = _barrierNodeShape,
                        Size = _barrierNodeTextureSize,
                        Alpha = 0.4f,
                        Blend = SpriteBlend.Additive,
                    }
                )
            );
        }

        var edges = new List<Entity>();
        var segmentCount = BarrierPathUtils.GetSegmentCount(desc.Points, desc.Closed);
        for (var i = 0; i < segmentCount; i++)
        {
            var (head, tail) = BarrierPathUtils.GetSegment(desc.Points, i);
            var vector = tail - head;
            var center = head + vector / 2;
            var edgeRot = TransformProjection.To3D(MathF.Atan2(vector.Y, vector.X));
            edges.Add(
                factory.Make(
                    World.Worlds[entity.WorldId],
                    commandBuffer,
                    new DrawableDescription()
                    {
                        Transform = new AbsoluteTransformOptions()
                        {
                            Translation = TransformProjection.To3D(center),
                            Rotation = edgeRot,
                        },
                        Texture = _barrierEdgePixel,
                        Color = _barrierEdgeColor,
                        Size = new Vector2(vector.Length(), _barrierEdgeWidth),
                        Alpha = 0.4f,
                        Blend = SpriteBlend.Additive,
                    }
                )
            );
        }

        commandBuffer.Set(in entity, new BarrierMembers(nodes.ToArray(), edges.ToArray()));
    }
}
